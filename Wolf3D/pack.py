# 把拍好的大圖切成影格、縮小、加上外框遮罩並打包
import re,io,json,base64,struct,sys
from PIL import Image,ImageFilter,ImageDraw
h=open('tmp/dom.html',encoding='utf-8').read(); m=re.search(r'id="png">([A-Za-z0-9+/=]+)<',h)
if not m: sys.exit('no image: '+h[:300])
big=Image.open(io.BytesIO(base64.b64decode(m[1]))).convert('RGBA'); info=json.load(open('tmp/scene.json')); N=448
fr=[big.crop((i%16*N,i//16*N,i%16*N+N,i//16*N+N)) for i in range(len(info['frames']))]
shown=[i for i,f in enumerate(info['frames']) if f]
C=120; W=16; sheet=Image.new('RGB',(C*W,C*((len(shown)+W-1)//W)),(185,205,198)); d=ImageDraw.Draw(sheet)
for n,i in enumerate(shown):
    im=fr[i].resize((C,C),Image.LANCZOS); x,y=n%W*C,n//W*C; sheet.paste(im,(x,y),im); a=next(k for k,v in info['acts'].items() if v['start']<=i<v['start']+v['count']*v.get('dirs',1)); d.rectangle((x,y,x+C-1,y+C-1),outline=(160,180,175)); d.line((x,y+102,x+C,y+102),fill=(160,180,175)); d.text((x+4,y+4),f"{a} {i-info['acts'][a]['start']}",fill=(40,40,40))
    b=fr[i].getchannel('A').getbbox()
    if b and (min(b)<=3 or max(b)>=N-3): print('CLIPPED',a,i,b)
sheet.save('dist/actions.png'); print('frames',len(shown))
# ---------- 打包：每格含彩色圖與白色外框，依 Act 順序，最後是眨眼 ----------
if len(shown)==len(fr):
    from PIL import ImageChops,ImageOps
    Z=224; R=4.5/200*N
    def outline(a): # 圓形擴張：用多個方向的位移取最大值
        import math
        a=ImageOps.expand(a,20); o=a # 留邊，避免位移時繞到另一側
        for r in (R,R*.6):
            for k in range(24):
                t=k*math.pi/12; o=ImageChops.lighter(o,ImageChops.offset(a,round(r*math.cos(t)),round(r*math.sin(t))))
        return ImageOps.crop(o.filter(ImageFilter.GaussianBlur(1.2)),20)
    order=['Sit','Walk','Stand','SwatL','SwatR','SwatB','Roll','Dizzy','Sleep','Blink','StandBlink']; blobs=[]; table=[]
    def cell(im,m): # x,y,w,h 各 2 位元組，接著逐列存 B G R A 外框 五個通道(與左鄰相減)，整體 deflate；顏色已乘透明度
        import zlib
        x0,y0,x1,y1=ImageChops.lighter(im.getchannel('A'),m).getbbox(); w,h=x1-x0,y1-y0; al=im.getchannel('A')
        ch=[ImageChops.multiply(im.getchannel(c),al).crop((x0,y0,x1,y1)).tobytes() for c in 'BGR']+[al.crop((x0,y0,x1,y1)).tobytes(),m.crop((x0,y0,x1,y1)).tobytes()]
        raw=bytearray()
        sub=[]
        for c in ch: # 整張一次相減
            q=Image.frombytes('L',(w,h),c); left=Image.new('L',(w,h),0); left.paste(q,(1,0)); sub.append(ImageChops.subtract_modulo(q,left).tobytes())
        for y in range(h):
            for c in sub: raw+=c[y*w:y*w+w]
        z=zlib.compressobj(9,zlib.DEFLATED,-15); return struct.pack('<4h',x0,y0,w,h)+z.compress(bytes(raw))+z.flush()
    for a in order:
        v=info['acts'][a]; table.append((len(blobs),v['count'],v.get('dirs',1)))
        for i in range(v['start'],v['start']+v['count']*v.get('dirs',1)):
            im=fr[i].resize((Z,Z),Image.LANCZOS); al=im.getchannel('A').point(lambda x:0 if x<4 else x); rgb=im.convert('RGB').point(lambda x:min(255,(x+2)//4*4)); rgb.paste((0,0,0),mask=al.point(lambda x:255 if x==0 else 0)); rgb.putalpha(al)
            m=outline(fr[i].getchannel('A')).resize((Z,Z),Image.LANCZOS).point(lambda x:min(255,(x+4)//8*8))
            blobs.append(cell(rgb,m))
    head=struct.pack('<i',len(blobs))+b''.join(struct.pack('<iii',*t) for t in table); pos=len(head)+4*(len(blobs)+1); off=[]
    for b in blobs: off.append(pos); pos+=len(b)
    off.append(pos)
    open('dist/wolf.sprites','wb').write(head+struct.pack('<%di'%len(off),*off)+b''.join(blobs)); print('wolf.sprites %d KB'%(pos//1024),'max frame %d KB'%(max(map(len,blobs))//1024))
