# python pack.py <動物> <份>：把一份大圖切成影格、縮小、加上外框遮罩；python pack.py <動物> all：合併成 <動物>.sprites 與總覽圖
import re,io,json,base64,struct,sys,pickle,glob
from PIL import Image,ImageFilter,ImageDraw,ImageChops,ImageOps
N=448; Z=224; R=4.5/200*N; C=90; W=26
def outline(a): # 圓形擴張：用多個方向的位移取最大值
    import math
    a=ImageOps.expand(a,20); o=a # 留邊，避免位移時繞到另一側
    for r in (R,R*.6):
        for k in range(24):
            t=k*math.pi/12; o=ImageChops.lighter(o,ImageChops.offset(a,round(r*math.cos(t)),round(r*math.sin(t))))
    return ImageOps.crop(o.filter(ImageFilter.GaussianBlur(1.2)),20)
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

NAME=sys.argv[1]; T=f'tmp/{NAME}/'; acts=json.load(open(T+'acts.json'))
if sys.argv[2]!='all':
    d=f'{T}p{sys.argv[2]}/'; h=open(d+'dom.html',encoding='utf-8').read(); m=re.search(r'id="png">([A-Za-z0-9+/=]+)<',h)
    if not m: sys.exit('no image: '+h[:300])
    Image.MAX_IMAGE_PIXELS=None; big=Image.open(io.BytesIO(base64.b64decode(m[1]))).convert('RGBA'); info=json.load(open(d+'scene.json')); out=[]
    for i,f in enumerate(info['frames']):
        if not f: out.append(None); continue
        fr=big.crop((i%16*N,i//16*N,i%16*N+N,i//16*N+N)); b=fr.getchannel('A').getbbox()
        if b and (min(b)<=3 or max(b)>=N-3): print('CLIPPED',i+info['first'],b)
        im=fr.resize((Z,Z),Image.LANCZOS); al=im.getchannel('A').point(lambda x:0 if x<4 else x); rgb=im.convert('RGB').point(lambda x:min(255,(x+2)//4*4)); rgb.paste((0,0,0),mask=al.point(lambda x:255 if x==0 else 0)); rgb.putalpha(al)
        o=outline(fr.getchannel('A')).resize((Z,Z),Image.LANCZOS).point(lambda x:min(255,(x+4)//8*8))
        out.append((cell(rgb,o),fr.resize((C,C),Image.LANCZOS).tobytes()))
    pickle.dump(out,open(d+'out.pkl','wb'))
else:
    fr=[]
    for k in range(len(glob.glob(T+'p*/scene.json'))): fr+=pickle.load(open(f'{T}p{k}/out.pkl','rb'))
    shown=[i for i,f in enumerate(fr) if f]; sheet=Image.new('RGB',(C*W,C*((len(shown)+W-1)//W)),(185,205,198)); d=ImageDraw.Draw(sheet)
    for n,i in enumerate(shown):
        im=Image.frombytes('RGBA',(C,C),fr[i][1]); x,y=n%W*C,n//W*C; sheet.paste(im,(x,y),im); a=next(k for k,v in acts.items() if v['start']<=i<v['start']+v['count']*v.get('dirs',1)); d.text((x+3,y+2),f"{a} {i-acts[a]['start']}",fill=(40,40,40))
    sheet.save(f'dist/{NAME}_actions.png'); print('frames',len(shown))
    if len(shown)==len(fr):
        blobs=[]; table=[]
        for a in ['Sit','Walk','Stand','SwatL','SwatR','SwatB','Roll','Dizzy','Sleep','Blink','StandBlink','SitDown','LieDown','Jog1','Jog2','Run','RollIn','LiftStand','LiftSit','Carry','ChaseIn','Chase','RollOut','CarryDizzy','LiftSitDizzy','SitDownShut','HeadShake','Sneeze','DigIn','Dig','BiteIn','Bite']:
            if a not in acts: table.append((len(blobs),0,1)); continue # 不是每種動物都會
            v=acts[a]; table.append((len(blobs),v['count'],v.get('dirs',1))); blobs+=[f[0] for f in fr[v['start']:v['start']+v['count']*v.get('dirs',1)]]
        head=struct.pack('<i',len(blobs))+b''.join(struct.pack('<iii',*t) for t in table); pos=len(head)+4*(len(blobs)+1); off=[]
        for b in blobs: off.append(pos); pos+=len(b)
        off.append(pos)
        open(f'dist/{NAME}.sprites','wb').write(head+struct.pack('<%di'%len(off),*off)+b''.join(blobs)); print(NAME+'.sprites %d KB'%(pos//1024),'max frame %d KB'%(max(map(len,blobs))//1024))
