//! Private hardware pipeline. No WARP, capture loop, polling thread or readback.
use super::*;
use std::{cell::RefCell, rc::Rc, time::{Duration, Instant}};
use anyhow::{Result, Context};
use windows::{core::Interface, Win32::{
    Graphics::{Direct3D::*, Direct3D11::*, Dxgi::{*,Common::*}},
    System::WinRT::Composition::ICompositorInterop,
}};

struct Pipeline {
    device: ID3D11Device, ctx: ID3D11DeviceContext, factory: IDXGIFactory2,
    vs: ID3D11VertexShader, ps: ID3D11PixelShader, night: ID3D11PixelShader,
    sampler: ID3D11SamplerState, params: ID3D11Buffer,
}
thread_local! {
    static CACHE: RefCell<Option<Rc<Pipeline>>> = const { RefCell::new(None) };
}

impl Pipeline {
    fn get() -> Result<Rc<Self>> {
        if let Some(p) = CACHE.with(|s|s.borrow().clone()) {
            if unsafe { p.device.GetDeviceRemovedReason() }.is_ok() {return Ok(p);}
            CACHE.with(|s|s.take());
        }
        // SAFETY: all COM outputs are owned, shader bytecode is compiled by fxc,
        // and this device is private to the owning compositor thread.
        unsafe {
            let mut out = None;
            D3D11CreateDevice(None,D3D_DRIVER_TYPE_HARDWARE,Default::default(),
                D3D11_CREATE_DEVICE_BGRA_SUPPORT,None,D3D11_SDK_VERSION,Some(&mut out),None,None)?;
            let device = out.context("hardware device")?;
            let ctx = device.GetImmediateContext()?;
            let adapter = device.cast::<IDXGIDevice>()?.GetAdapter()?;
            let factory = adapter.GetParent::<IDXGIFactory2>()?;
            let (mut vs,mut ps,mut sampler,mut params)=(None,None,None,None);
            device.CreateVertexShader(include_bytes!("day-vs.cso"),None,Some(&mut vs))?;
            device.CreatePixelShader(include_bytes!("day-ps.cso"),None,Some(&mut ps))?;
            let mut night=None;
            device.CreatePixelShader(include_bytes!("night-ps.cso"),None,Some(&mut night))?;
            device.CreateSamplerState(&D3D11_SAMPLER_DESC {
                Filter:D3D11_FILTER_MIN_MAG_LINEAR_MIP_POINT,
                AddressU:D3D11_TEXTURE_ADDRESS_CLAMP, AddressV:D3D11_TEXTURE_ADDRESS_CLAMP,
                AddressW:D3D11_TEXTURE_ADDRESS_CLAMP, ComparisonFunc:D3D11_COMPARISON_NEVER,
                MaxAnisotropy:1, ..Default::default()
            },Some(&mut sampler))?;
            device.CreateBuffer(&D3D11_BUFFER_DESC {ByteWidth:32,BindFlags:D3D11_BIND_CONSTANT_BUFFER.0 as u32,
                ..Default::default()},None,Some(&mut params))?;
            let p = Rc::new(Self {device,ctx,factory,vs:vs.context("VS")?,ps:ps.context("PS")?,night:night.context("night PS")?,
                sampler:sampler.context("sampler")?,params:params.context("constants")?});
            let name=adapter.GetDesc()?.Description;
            muelle_shell::log::line(&format!("GlassLens hardware {}",String::from_utf16_lossy(&name).trim_end_matches(char::from(0))));
            CACHE.with(|s|s.replace(Some(p.clone())));
            Ok(p)
        }
    }
}

pub(super) struct Surface {
    pipeline: Rc<Pipeline>, chain: IDXGISwapChain1, view: ID3D11RenderTargetView,
    grid: Option<ID3D11ShaderResourceView>, input: ID3D11ShaderResourceView, constants:[f32;8], last:Instant,
}

impl Surface {
    pub(super) fn create(gfx:&Gfx, frame:&IconImage, radius:f32, scale:f32, dark:Option<bool>) -> Result<(Self,CompositionSurfaceBrush)> {
        let (w,h)=(frame.width,frame.height);
        anyhow::ensure!(w>0 && h>0 && w<=4096 && h<=4096 && frame.bgra.len()==(w*h*4) as usize);
        let pipeline=Pipeline::get()?;
        let device=&pipeline.device;
        let sample=DXGI_SAMPLE_DESC {Count:1,Quality:0};
        let format=DXGI_FORMAT_B8G8R8A8_UNORM;
        // SAFETY: BGRA dimensions and pitch checked above, data copied synchronously.
        unsafe {
            let chain=pipeline.factory.CreateSwapChainForComposition(device,&DXGI_SWAP_CHAIN_DESC1 {
                Width:w,Height:h,Format:format,SampleDesc:sample,BufferUsage:DXGI_USAGE_RENDER_TARGET_OUTPUT,
                BufferCount:2,Scaling:DXGI_SCALING_STRETCH,SwapEffect:DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL,
                AlphaMode:DXGI_ALPHA_MODE_PREMULTIPLIED,..Default::default()
            },None)?;
            let target:ID3D11Texture2D=chain.GetBuffer(0)?;
            let (mut view,mut tex,mut input)=(None,None,None);
            device.CreateRenderTargetView(&target,None,Some(&mut view))?;
            device.CreateTexture2D(&D3D11_TEXTURE2D_DESC {Width:w,Height:h,MipLevels:1,ArraySize:1,
                Format:format,SampleDesc:sample,Usage:D3D11_USAGE_IMMUTABLE,BindFlags:D3D11_BIND_SHADER_RESOURCE.0 as u32,
                ..Default::default()},Some(&D3D11_SUBRESOURCE_DATA {pSysMem:frame.bgra.as_ptr().cast(),
                SysMemPitch:w*4,SysMemSlicePitch:0}),Some(&mut tex))?;
            device.CreateShaderResourceView(&tex.context("texture")?,None,Some(&mut input))?;
            // Build the old five-pixel averages only once per opening.
            let grid = if dark.is_some() {
                let pixels=night_grid(frame);
                let cols=w.div_ceil(5);
                let (mut small,mut srv)=(None,None);
                device.CreateTexture2D(&D3D11_TEXTURE2D_DESC {Width:cols,Height:h.div_ceil(5),
                    MipLevels:1,ArraySize:1,Format:format,SampleDesc:sample,Usage:D3D11_USAGE_IMMUTABLE,
                    BindFlags:D3D11_BIND_SHADER_RESOURCE.0 as u32,..Default::default()},
                    Some(&D3D11_SUBRESOURCE_DATA {pSysMem:pixels.as_ptr().cast(),
                    SysMemPitch:cols*4,SysMemSlicePitch:0}),Some(&mut small))?;
                device.CreateShaderResourceView(&small.context("grid")?,None,Some(&mut srv))?;
                Some(srv.context("grid view")?)
            } else {None};
            let interop:ICompositorInterop=gfx.compositor.cast()?;
            let surface=interop.CreateCompositionSurfaceForSwapChain(&chain)?;
            let brush=gfx.compositor.CreateSurfaceBrushWithSurface(&surface)?;
            let mut result=Self{pipeline,chain,grid,view:view.context("RTV")?,input:input.context("SRV")?,
                constants:[w as f32,h as f32,radius,scale,w as f32*0.5,0.,if dark==Some(true){1.}else{0.},0.],last:Instant::now()};
            result.draw(DXGI_PRESENT(0))?;
            Ok((result,brush))
        }
    }
    pub(super) fn update(&mut self,x:f32,y:f32) -> bool {
        if self.last.elapsed()<Duration::from_millis(22) {return true;}
        let [w,h,_,_,a,b,_,_]=self.constants;
        if x<0. || y<0. || x>w || y>h || (x-a).abs()+(y-b).abs()<2. {return true;}
        self.constants[4]=x;
        self.constants[5]=y;
        self.constants[7]=1.;
        self.last=Instant::now();
        match self.draw(DXGI_PRESENT_DO_NOT_WAIT) {
            Ok(())=>true,
            Err(e)=>e.downcast_ref::<windows::core::Error>().is_some_and(|e| e.code()==DXGI_ERROR_WAS_STILL_DRAWING),
        }
    }
    fn draw(&mut self, flags:DXGI_PRESENT)->Result<()> {
        let p=&self.pipeline;
        let c=&p.ctx;
        // SAFETY: dedicated immediate context; exactly 32 bytes for the constant buffer.
        unsafe {
            c.UpdateSubresource(&p.params,0,None,self.constants.as_ptr().cast(),0,0);
            c.IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
            c.VSSetShader(&p.vs,None);
            c.PSSetShader(if self.grid.is_some(){&p.night}else{&p.ps},None);
            c.PSSetSamplers(0,Some(&[Some(p.sampler.clone())]));
            c.PSSetConstantBuffers(0,Some(&[Some(p.params.clone())]));
            c.PSSetShaderResources(0,Some(&[Some(self.input.clone()),self.grid.clone()]));
            c.RSSetViewports(Some(&[D3D11_VIEWPORT {Width:self.constants[0],Height:self.constants[1],
                MaxDepth:1.,..Default::default()}]));
            c.OMSetRenderTargets(Some(&[Some(self.view.clone())]),None);
            c.Draw(3,0);
            c.ClearState();
            self.chain.Present(0,flags).ok()?;
        }
        Ok(())
    }
}

// BGRA block averages, including fractional blocks on the right and bottom.
fn night_grid(frame:&IconImage)->Vec<[u8;4]> {
    let (w,h)=(frame.width as usize,frame.height as usize);
    let mut result=Vec::with_capacity(w.div_ceil(5)*h.div_ceil(5));
    for y in (0..h).step_by(5) {
        for x in (0..w).step_by(5) {
            let mut sum=[0u32;3];
            let (ww,hh)=((w-x).min(5),(h-y).min(5));
            for j in y..y+hh {
                let k=(j*w+x)*4;
                for pixel in frame.bgra[k..k+ww*4].chunks_exact(4) {
                    for c in 0..3 {sum[c]+=pixel[c] as u32;}
                }
            }
            let [b,g,r]=sum.map(|v|(v/(ww*hh) as u32) as u8);
            result.push([b,g,r,255]);
        }
    }
    result
}
