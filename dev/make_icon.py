from pathlib import Path
from PIL import Image,ImageDraw
from io import BytesIO
import struct
root=Path(__file__).resolve().parents[1]
sizes=[16,20,24,32,40,48,64,96,128,256]
def draw(n):
    k=8*n/100
    im=Image.new("RGBA",(8*n,8*n))
    d=ImageDraw.Draw(im)
    black='#131620';red='#EE233F';white='#FFFFFF'
    def poly(color,points,italic=False):
        d.polygon([(round((x+(50-y)*.16 if italic else x)*k),round(y*k)) for x,y in points],color)
    d.rounded_rectangle((round(2*k),round(2*k),round(98*k)-1,round(98*k)-1),radius=round(19*k),fill=black)
    poly(red,[(2,28),(98,16),(98,73),(2,85)])
    if n>=32:
        poly(red,[(16,25),(58,12),(48,20)])
        poly(red,[(84,75),(42,88),(52,80)])
    if n>=24:
        poly(white,[(10,31),(31,31),(36,36),(36,52),(31,57),(20,57),(20,70),(10,70)],True)
        poly(red,[(20,39),(27,39),(27,49),(20,49)],True)
        poly(white,[(39,31),(63,31),(63,40),(48,40),(48,46),(59,46),(64,51),(64,65),(59,70),(38,70),(38,61),(54,61),(54,54),(39,54)],True)
        poly(white,[(66,31),(91,31),(91,40),(83,40),(83,70),(73,70),(73,40),(66,40)],True)
    else:
        poly(white,[(29,29),(74,29),(74,40),(43,40),(43,46),(66,46),(72,52),(72,66),(66,72),(28,72),(28,60),(58,60),(58,56),(29,56)],True)
    return im.resize((n,n),Image.Resampling.LANCZOS)
images=[]
sheet=Image.new("RGB",(350,150),'#383e4a')
x=10
for n in sizes:
    im=draw(n)
    data=BytesIO()
    im.save(data,format='PNG')
    images.append(data.getvalue())
    if n in (16,24,32,48,128):
        sheet.paste(im,(x,75-n//2),im);x+=n+18
sheet.save(root/'dev/icon-preview.png')
with (root/'P5T.ico').open('wb') as f:
    f.write(struct.pack('<HHH',0,1,len(sizes)))
    pos=6+16*len(sizes)
    for n,data in zip(sizes,images):
        f.write(struct.pack('<BBBBHHII',n%256,n%256,0,0,1,32,len(data),pos))
        pos+=len(data)
    f.write(b''.join(images))
