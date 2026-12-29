//! Match DesktopTools/Lens.cs. Keep a clean source only while the flyout is open.
#[path="gpu.rs"]
mod gpu;
use crate::gfx::Gfx;
use muelle_shell::{icons::IconImage, screen};
use windows::{UI::Composition::CompositionSurfaceBrush, Win32::Foundation::RECT};

pub(super) struct Lens {
    rect: RECT,
    gpu: Option<gpu::Surface>,
    mode: Option<bool>,
    daylight: bool,
    pub shadow: f32,
    frame: IconImage,
    pub brush: CompositionSurfaceBrush,
    pub light: bool,
}

impl super::MenuBar {
    pub(super) fn island_popup(
        &mut self, gfx: &Gfx, look: &super::Look,
        layers: &windows::UI::Composition::VisualCollection,
        geometry: super::island::IslandGeometry, height: f32, radius: f32,
    ) -> anyhow::Result<windows::UI::Composition::VisualCollection> {
        if look.material == crate::appearance::Material::LiquidGlass && look.glass.is_translucent() {
            let left = look.screen.left + geometry.left.round() as i32;
            let top = look.screen.top + geometry.top.round() as i32;
            let rect = RECT { left, top, right: left + geometry.width.round() as i32,
                              bottom: top + height.round() as i32 };
            Lens::refresh(&mut self.island_lens, gfx, rect, radius, geometry.scale, Some(look.light), look.system_light);
        } else {
            self.island_lens = None;
        }
        super::island::popup_with_lens(gfx, look.popup_theme(), layers, geometry,
            height, radius, self.island_lens.as_ref())
    }
}

impl Lens {
    pub(super) fn motion(&mut self,x:f32,y:f32) {
        if let Some(surface)=&mut self.gpu {
            if !surface.update(x-self.rect.left as f32,y-self.rect.top as f32) {
                self.gpu=None;
                muelle_shell::log::line("GlassLens present failed, holding last frame");
            }
        }
    }
    pub fn refresh(slot: &mut Option<Self>, gfx: &Gfx, rect: RECT, radius: f32, scale: f32, mode: Option<bool>, daylight: bool) {
        if slot.as_ref().is_some_and(|old| old.rect == rect && old.mode == mode && old.daylight == daylight) { return; }
        let previous = slot.take();
        let Some(mut frame) = screen::capture(rect) else { return };
        // When switching directly between adjacent items, exclude the previous
        // flyout's contents from the overlap.
        if let Some(old) = previous {
            let x = rect.left.max(old.rect.left);
            let end = rect.right.min(old.rect.right);
            if end > x {
                let n = (end-x) as usize * 4;
                for y in rect.top.max(old.rect.top)..rect.bottom.min(old.rect.bottom) {
                    let offset = |r: RECT| ((y-r.top)*(r.right-r.left)+x-r.left) as usize * 4;
                    let (a,b) = (offset(rect),offset(old.rect));
                    frame.bgra[a..a+n].copy_from_slice(&old.frame.bgra[b..b+n]);
                }
            }
        }
        let light = mode.unwrap_or_else(|| preview_light(&frame));
        let shadow = if daylight && light {
            // Local contrast distinguishes text and icons from a flat bright window.
            let mut contrast = 0f32;
            let mut n = 0usize;
            let stride = frame.width as usize * 4;
            for row in frame.bgra.chunks_exact(stride) {
                for p in row.chunks_exact(32) {
                    contrast += p[1].abs_diff(p[17]) as f32;
                    n += 1;
                }
            }
            0.27 + 0.33 * (contrast / n.max(1) as f32 / 20.).min(1.)
        } else { 0.42 };
        if daylight || !light {
            match gpu::Surface::create(gfx,&frame,radius,scale,(!light).then_some(mode.is_some())) {
                Ok((gpu,brush)) => {
                    *slot=Some(Self {rect,mode,frame,brush,light,daylight,shadow,gpu:Some(gpu)});
                    return;
                }
                Err(e) => muelle_shell::log::line(&format!("GlassLens fallback {e:#}")),
            }
        }
        let (face,light) = bend(&frame,radius,scale,mode,daylight);
        let Ok(surface) = gfx.image_surface(&face) else {return};
        let Ok(brush) = gfx.compositor.CreateSurfaceBrushWithSurface(&surface) else {return};
        *slot = Some(Self {rect, mode, frame, brush, light, daylight, shadow, gpu:None});
    }
}

fn preview_light(frame:&IconImage)->bool {
    let (w,h)=(frame.width as usize,frame.height as usize);
    let mut sum=0u32;
    let mut n=0;
    for y in 0..5 {for x in 0..9 {
        let (u,v)=(w*(2*x+1)/18,h*(2*y+1)/10);
        for j in v.saturating_sub(2)..(v+3).min(h) {
            for i in u.saturating_sub(2)..(u+3).min(w) {
                let k=(j*w+i)*4;
                sum+=72*frame.bgra[k] as u32+715*frame.bgra[k+1] as u32+213*frame.bgra[k+2] as u32;
                n+=1;
            }
        }
    }}
    sum>=153000*n
}

fn bend(frame: &IconImage, radius: f32, scale: f32, mode: Option<bool>, daylight: bool) -> (IconImage,bool) {
    let (w,h) = (frame.width as usize,frame.height as usize);
    let block = 5;
    let (sw,sh) = (w.div_ceil(block),h.div_ceil(block));
    let mut grid = vec![[0f32;3]; sw*sh];
    for (i,p) in frame.bgra.chunks_exact(4).enumerate() {
        let cell = &mut grid[i/w/block*sw+i%w/block];
        for ch in 0..3 {cell[ch] += p[ch] as f32;}
    }
    for (i,cell) in grid.iter_mut().enumerate() {
        let count = block.min(w-i%sw*block)*block.min(h-i/sw*block);
        for v in cell { *v = (*v/count as f32).floor(); }
    }
    let sample = |x:f32,y:f32| {
        let axis = |v:f32,n:usize| {
            let a = ((v+0.5)/block as f32-0.5).clamp(0.,(n-1) as f32);
            (a as usize,(a as usize+1).min(n-1),a.fract())
        };
        let (x0,x1,u) = axis(x,sw);
        let (y0,y1,v) = axis(y,sh);
        std::array::from_fn::<_,3,_>(|ch| {
            let line = |j:usize| grid[j*sw+x0][ch]*(1.-u)+grid[j*sw+x1][ch]*u;
            line(y0)*(1.-v)+line(y1)*v
        })
    };
    let luma = |[b,g,r]:[f32;3]| b*0.0722+g*0.7152+r*0.2126;
    let (fw,fh) = (w as f32,h as f32);
    let mut sum = 0.;
    for y in 0..5 {for x in 0..9 {
        sum += luma(sample(fw*(x as f32+0.5)/9.,fh*(y as f32+0.5)/5.));
    }}
    let light = mode.unwrap_or(sum >= 153.*45.);
    let clear = daylight && light;
    let mut bgra = vec![255;w*h*4];
    let r = radius.min(fw.min(fh)*0.5);
    for (i,out) in bgra.chunks_exact_mut(4).enumerate() {
        let (x,y) = ((i%w) as f32+0.5,(i/w) as f32+0.5);
        let (dx,dy) = (x-fw*0.5,y-fh*0.5);
        let (ax,ay) = (dx.abs()-fw*0.5+r,dy.abs()-fh*0.5+r);
        let (u,v) = (ax.max(0.),ay.max(0.));
        let len = (u*u+v*v).sqrt();
        let distance = r-len-ax.max(ay).min(0.);
        let depth = distance.max(0.)/scale;
        // Premultiplied coverage avoids nesting a nine-grid inside a mask brush.
        let coverage = (distance+0.5).clamp(0.,1.);
        out[3] = (255.*coverage).round() as u8;
        let (nx,ny) = if len>0.001 {(u/len,v/len)} else if ax>=ay {(1.,0.)} else {(0.,1.)};
        let (nx,ny) = (nx*dx.signum(),ny*dy.signum());
        let edge = (1.-depth/12.).max(0.);
        // A wider curved lip concentrates detail at the boundary. Keep the
        // interior almost registered with the live layer to avoid double text.
        let lip = (1.-depth/17.).max(0.);
        let bend = if clear { lip*lip*(12.+5.*lip)*scale }
                   else { edge*edge*(11.+2.*edge)*scale };
        let zoom = if clear { 0.004 } else { 0.013 };
        let sx = (x-nx*bend-dx*zoom).clamp(0.,fw-1.);
        let sy = (y-ny*bend-dy*zoom).clamp(0.,fh-1.);
        let k = (sy as usize*w+sx as usize)*4;
        let incidence = nx*0.59+ny*0.81;
        let shine = edge*(incidence*26.-10.)+(1.-depth/2.4).max(0.)*(49.-incidence*71.);
        let clarity = if mode.is_some() { 0.045+0.865*edge } else { 0.10+0.81*edge };
        let blurred = sample(sx,sy);
        let l = luma(blurred);
        if clear {
            let bright = ((l-165.)/85.).clamp(0.,1.);
            let rim = (1.-depth/2.1).max(0.);
            let bevel = (1.-(depth-3.5).abs()/3.5).max(0.);
            let hairline = (1.-(depth-0.5).abs()/0.95).max(0.);
            // Paired reflection and absorption remain visible even on pure white.
            let reflection = rim*(56.-54.*incidence) + lip*lip*incidence*17.;
            let cut = bright*(hairline*(32.+20.*incidence)+bevel*(18.-9.*incidence));
            let highlight = reflection.min(255.-l) - cut;
            let lift = if l<159. {(159.-l)/(245.-l)} else { 0. };
            let clarity = 0.16 + 0.69*lip*lip;
            let wash = bright*(0.35 + 0.65*y/fh + 0.65*lip);
            for ch in 0..3 {
                let raw = frame.bgra[k+ch] as f32;
                // Limit high contrast strokes under labels, retain chroma and contours.
                let detail = raw-blurred[ch];
                let bound = 62.+193.*lip;
                let base = l+1.24*(blurred[ch]-l)+detail.clamp(-bound,bound)*clarity;
                let tone = base+([249.,244.,238.][ch]-base)*lift*(1.-0.94*lip);
                let value = tone + highlight - wash*[1.,6.,10.][ch];
                out[ch] = (value.clamp(0.,255.)*coverage) as u8;
            }
            continue;
        }
        let lift = if l<146. {(146.-l)/(245.-l)} else {0.};
        let mix = (0.025+0.92*lift)*(1.-0.90*edge);
        let gain = (104./l.max(1.)).min(1.);
        for ch in 0..3 {
            let value = (l+1.22*(blurred[ch]-l))*(1.-clarity)+frame.bgra[k+ch] as f32*clarity;
            let tone = if light {value*(1.-mix)+[248.,241.,235.][ch]*mix}
                else if mode.is_some() {value*(gain+(1.-gain)*edge)*0.96+[9.,4.,2.][ch]}
                else {value*(gain+(1.-gain)*edge)*0.89+[16.,7.,3.][ch]};
            out[ch] = ((tone+shine).clamp(0.,255.)*coverage) as u8;
        }
    }
    (IconImage{width:frame.width,height:frame.height,bgra},light)
}
