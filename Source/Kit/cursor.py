from PIL import Image,ImageDraw,ImageFilter
import struct
from pathlib import Path
out=Path(__file__).parent/'Cursors'
out.mkdir(exist_ok=True)
def render(name,n):
 s=n/32*8
 size=n*8
 mask=Image.new('L',(size,size))
 d=ImageDraw.Draw(mask)
 def line(pts,w):
  pts=[(round(x*s),round(y*s)) for x,y in pts]
  d.line(pts,fill=255,width=round(w*s),joint='curve')
  for x,y in (pts[0],pts[-1]):
   r=w*s/2;d.ellipse((x-r,y-r,x+r,y+r),fill=255)
 if name in ('Arrow','Help'):
  d.polygon([(round(x*s),round(y*s)) for x,y in [(3,2),(3,22),(8.25,16.9),(12.2,26.3),(15.3,25),(11.4,15.8),(18.9,15.8)]],fill=255)
  if name=='Help':
   line([(19,6),(20,4),(23,4),(24,5),(24,7),(22,9),(22,10)],1.8);line([(22,13),(22,13)],2)
 elif name=='Hand':
  line([(11,17),(11,4.5)],4.6)
  for x,y in [(15.5,10),(20,11),(24,13)]:
   line([(x,19),(x,y)],4.6)
  line([(13,24),(5,15)],5.1)
  d.polygon([(round(x*s),round(y*s)) for x,y in [(9,15),(23,14),(26,16),(26,21),(23,27),(13,27),(8,19)]],fill=255)
 elif name=='IBeam':
  for k in [1,-1]:
   line([(12,16+k*10),(14,16+k*10),(16,16+k*8),(18,16+k*10),(20,16+k*10)],1.6)
  line([(16,8),(16,24)],1.7)
 elif name=='Crosshair':
  line([(16,5),(16,27)],1.6);line([(5,16),(27,16)],1.6)
 else:
  import math
  for ang in {'SizeWE':[0],'SizeNS':[90],'SizeNWSE':[45],'SizeNESW':[135],'SizeAll':[0,90]}[name]:
   for side in [1,-1]:
    a=math.radians(ang)
    def rot(x,y):return (16+side*(x*math.cos(a)-y*math.sin(a)),16+side*(x*math.sin(a)+y*math.cos(a)))
    line([rot(0,0),rot(9,0)],1.8)
    d.polygon([(round(x*s),round(y*s)) for x,y in [rot(12,0),rot(5.8,-4.6),rot(5.8,4.6)]],fill=255)
 border=mask.filter(ImageFilter.MaxFilter(2*round(1.12*s)+1))
 shadow=Image.new('L',(size,size));shadow.paste(border,(0,round(s)))
 im=Image.new('RGBA',(size,size),(0,0,0,0));im.putalpha(shadow.filter(ImageFilter.GaussianBlur(0.8*s)).point(lambda v:int(v*.39)))
 im.paste((255,255,255,255),(0,0,size,size),border)
 im.paste((12,12,14,255),(0,0,size,size),mask)
 return im.resize((n,n),Image.Resampling.LANCZOS)
for name in ['Arrow','Help','Hand','IBeam','Crosshair','SizeWE','SizeNS','SizeNWSE','SizeNESW','SizeAll']:
 sizes=[32,40,48,64,80,96]
 table=struct.pack('<HHH',0,2,len(sizes));blob=b''
 for n in sizes:
  im=render(name,n).transpose(Image.Transpose.FLIP_TOP_BOTTOM)
  bits=im.tobytes('raw','BGRA')
  pad=((n+31)//32)*4
  andmask=bytearray(pad*n)
  for i,v in enumerate(bits[3::4]):
   if v==0:andmask[i//n*pad+(i%n)//8]|=128>>(i%8)
  dib=struct.pack('<IiiHHIIiiII',40,n,n*2,1,32,0,len(bits),0,0,0,0)+bits+andmask
  x,y=(3,2) if name in ('Arrow','Help') else (11,3) if name=='Hand' else (16,16)
  table+=struct.pack('<BBBBHHII',n,n,0,0,round(x*n/32),round(y*n/32),len(dib),6+16*len(sizes)+len(blob))
  blob+=dib
 (out/(name+'.cur')).write_bytes(table+blob)

