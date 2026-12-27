"""Fallout 76 haber resmindeki yaziyi Turkce yazar. Yalniz degisen 4x4 bloklar BC7 (mod 6) olarak yeniden kodlanir, gerisi bayt bayt ayni kalir."""
import sys
from PIL import Image,ImageDraw,ImageFont,ImageFilter,ImageChops
src,out=sys.argv[1:3]; raw=bytearray(open(src,'rb').read()); H=148
im=Image.open(src).convert('RGB'); w,h=im.size; X0,Y0,X1,Y1=84,476,920,716
sub=im.crop((X0,Y0,X1,Y1)); sw,sh=sub.size; P=list(sub.getdata())
mk=Image.new('L',sub.size); mk.putdata([255 if (r>130 and g<110 and r-g>75) or min(r,g,b)>120 else 0 for r,g,b in P]); mk=mk.filter(ImageFilter.MaxFilter(13)); K=[v>0 for v in mk.getdata()]
ters=ImageChops.invert(mk); kara=Image.composite(Image.new('RGB',sub.size),sub,mk); bg=list(P); kal=set(i for i,v in enumerate(K) if v)
for s in (6,14,30,60,120):
    a=list(kara.filter(ImageFilter.GaussianBlur(s)).getdata()); b=list(ters.filter(ImageFilter.GaussianBlur(s)).getdata())
    for i in list(kal):
        if b[i]>=60 or s==120: bg[i]=tuple(min(255,int(c*255/max(1,b[i]))) for c in a[i]); kal.discard(i)
B=Image.new('RGB',sub.size); B.putdata(bg); B=Image.composite(B.filter(ImageFilter.GaussianBlur(4)),sub,mk)
# dolgunun duz durmamasi icin cevredeki doku eklenir
y=list(sub.getdata()); z=list(sub.filter(ImageFilter.GaussianBlur(5)).getdata()); q=list(B.getdata())
for i,v in enumerate(K):
    if v:
        for d in (150,-150,97,-97,60,-60):
            j=i+d*sw
            if 0<=j<len(K) and not K[j]: q[i]=tuple(max(0,min(255,int(c+(e-f)*.8))) for c,e,f in zip(q[i],y[j],z[j])); break
L=Image.new('RGB',sub.size); L.putdata(q)
def yaz(t,cx,ust,boy,en,renk):
    f=ImageFont.truetype(r'C:\Windows\Fonts\impact.ttf',300); bx=f.getbbox(t); E=f.getbbox('E'); K=Image.new('L',(bx[2]-bx[0]+20,520),0); ImageDraw.Draw(K).text((10-bx[0],100),t,font=f,fill=255)
    o=boy/(E[3]-E[1]); K=K.resize((en,int(520*o)),Image.LANCZOS); L.paste(Image.new('RGB',K.size,renk),(int(cx-en/2),int(ust-(100+E[1])*o)),K)
cx=501-X0; red=(203,33,41)
yaz('EVCİL HAYVAN',cx,510-Y0,72,640,red); yaz('EĞİTMENİ',cx,607-Y0,72,440,red); yaz('PAKETİ',cx,693-Y0,20,92,(255,255,255))
yeni=im.copy(); yeni.paste(L,(X0,Y0)); W4=[0,4,9,13,17,21,26,30,34,38,43,47,51,55,60,64]
def blok(px):
    c=[sum(p[k] for p in px)/16 for k in range(3)]; D=[[p[k]-c[k] for k in range(3)] for p in px]; v=max(D,key=lambda d:sum(x*x for x in d))
    for _ in range(8):
        t=[sum(a*b for a,b in zip(d,v)) for d in D]; v=[sum(a*d[k] for a,d in zip(t,D)) for k in range(3)]; n=sum(x*x for x in v)**.5 or 1; v=[x/n for x in v]
    t=[sum(a*b for a,b in zip(d,v)) for d in D]; Q=[[max(0,min(127,round((c[k]+v[k]*u-1)/2))) for k in range(3)] for u in (min(t),max(t))]
    pal=[[((64-g)*(Q[0][k]*2+1)+g*(Q[1][k]*2+1)+32)>>6 for k in range(3)] for g in W4]
    ix=[min(range(16),key=lambda i:sum((a-b)**2 for a,b in zip(p,pal[i]))) for p in px]
    if ix[0]>7: Q=Q[::-1]; ix=[15-i for i in ix]
    n=1<<6; s=7
    for k in range(3):
        for e in Q: n|=e[k]<<s; s+=7
    for e in (127,127): n|=e<<s; s+=7
    n|=3<<s; s+=2
    for i,g in enumerate(ix): n|=g<<s; s+=3 if i==0 else 4
    assert s==128; return n.to_bytes(16,'little')
d=0
for y4 in range(Y0//4,Y1//4):
    for x4 in range(X0//4,X1//4):
        k=(x4*4,y4*4,x4*4+4,y4*4+4); a=yeni.crop(k)
        if a.tobytes()==im.crop(k).tobytes(): continue
        o=H+(y4*(w//4)+x4)*16; raw[o:o+16]=blok(list(a.getdata())); d+=1
open(out,'wb').write(raw); son=Image.open(out).convert('RGB'); son.save(out+'.png')
f=ImageChops.difference(son,yeni).getdata(); print('blok',d,'bayt',len(raw),'en buyuk fark',max(max(p) for p in f))
