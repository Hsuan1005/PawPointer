# 開發用：模型與草圖的並排、疊圖與輪廓誤差
import sys
from PIL import Image, ImageChops, ImageFilter
d=sys.argv[1]
ref=Image.new('RGB',(1344,756),(235,235,234)); ref.paste(Image.open(d+'/a.png').convert('RGB'),(0,100)); ref.paste(Image.open(d+'/b.png').convert('RGB'),(646,100))
me=Image.open(d+'/me.png').convert('RGB').crop((0,0,1344,756))
def mask(im):
    d=ImageChops.difference(im,Image.new('RGB',im.size,(233,233,231))); h=im.convert('HSV').split()
    return ImageChops.lighter(d.convert('L').point(lambda v:255 if v>75 else 0),h[1].point(lambda v:255 if v>22 else 0)).filter(ImageFilter.MedianFilter(5))
A,B=mask(ref),mask(me)
for n,x0,x1 in(('front',0,430),('side',440,950),('back',935,1344)):
    a=A.crop((x0,100,x1,650));b=B.crop((x0,100,x1,650)); i=ImageChops.darker(a,b).histogram()[255]; u=ImageChops.lighter(a,b).histogram()[255]; print(n,'overlap %.1f%%'%(100*i/u))
o=Image.merge('RGB',(A,B,B)).crop((60,130,1290,660)) # 紅=模型少了, 青=模型多了
w=Image.new('RGB',(1230,1590)); w.paste(ref.crop((60,130,1290,660)),(0,0)); w.paste(me.crop((60,130,1290,660)),(0,530)); w.paste(o,(0,1060)); w.save(d+'/cmp.png')
for n,p in dict(fur_side=(690,500),fur_head=(245,250),fur_back=(1090,350),cream=(245,500),muzzle=(200,390),dark=(180,622),bg=(20,300)).items(): print(n,ref.getpixel(p),me.getpixel(p))
