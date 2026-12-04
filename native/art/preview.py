# Draws every icon of icons.txt enlarged (and at real size) on the app's silver background.
import sys
from PIL import Image, ImageDraw
def parse(path):
    icons=[]; cur=None
    for line in open(path, encoding='utf-8'):
        line=line.rstrip('\n')
        if not line or line.startswith('# '): continue
        if ' ' in line:
            name,cat,col=line.split(); cur={'name':name,'cat':cat,'color':col,'rows':[]}; icons.append(cur)
        else:
            cur['rows'].append(line)
    return icons
def hexc(h): return tuple(int(h[i:i+2],16) for i in (1,3,5))
def mix(a,b,t): return tuple(int(round(a[i]+(b[i]-a[i])*t)) for i in range(3))
SLATE=(0x56,0x61,0x6B); PAPER=(0xF4,0xF3,0xEF)
def pal(main):
    m=hexc(main)
    return {'#':SLATE,'w':PAPER,'l':(0xBA,0xC1,0xC6),'m':(0x8B,0x93,0x99),'o':m,'+':mix(m,PAPER,0.5),'-':mix(m,SLATE,0.35)}
icons=parse(sys.argv[1])
bad=[i['name'] for i in icons if len(i['rows'])!=16 or any(len(r)!=16 for r in i['rows'])]
print(len(icons),'icons; bad:',bad)
S=int(sys.argv[3]) if len(sys.argv)>3 else 5; cols=7; cell=16*S+48
rows=(len(icons)+cols-1)//cols
img=Image.new("RGB",(max(cols*cell,14*22+60+28*22),rows*(cell+14)+40),(192,192,192))
d=ImageDraw.Draw(img)
for k,ic in enumerate(icons):
    p=pal(ic['color']); ox=(k%cols)*cell+14; oy=(k//cols)*(cell+14)+6
    for y,r in enumerate(ic['rows']):
        for x,ch in enumerate(r[:16]):
            if ch=='.': continue
            c=p.get(ch,(255,0,255))
            d.rectangle([ox+x*S,oy+y*S,ox+x*S+S-1,oy+y*S+S-1],fill=c)
            img.putpixel((ox+16*S+4+x, oy+y), c)
    d.text((ox,oy+16*S+3),ic['name'],fill=(0,0,0))
# real-size strip, together with some of the app's own icons
strip_y=rows*(cell+14)+10
x=14
import glob,os
for f in sorted(glob.glob('Resources/Icons/*.png'))[:14]:
    im=Image.open(f).convert('RGBA')
    if im.size!=(16,16): continue
    img.paste(im,(x,strip_y),im); x+=22
x+=20
for ic in icons:
    p=pal(ic['color'])
    for yy,r in enumerate(ic['rows']):
        for xx,ch in enumerate(r):
            if ch!='.': img.putpixel((x+xx,strip_y+yy),p[ch])
    x+=22
img.save(sys.argv[2])
