import os
sp=os.environ['SPD']; O=[]
def cover(n,*L,o=None):
    O.append('@'+n); 
    if o: O.append('o|'+o)
    O.extend(L)
def t(font,box,fill,stroke,text,opt=''): return f't|{font}|{box}|{fill}|{stroke}|{text}|{opt}'
LG='luckiestguy-400';BA='bangers-400';PM='permanentmarker-400';KA='oleoscript-400';TB='timesbd';TBI='timesbi';TI='times';OS='oswald-700';BC='barlowcondensed-700';AB='abrilfatface-400';CR='creepster-400';TR='trebuc';RY='rye-400';SK='skranji-700';CH='chewy-400';UL='ultra-400';BV='bevan-400';BO='boogaloo-400';YT='yellowtail-400';AR='arialbd';CA='calibri';CB='calibrib';VB='verdanab';BB='berkshire'
# --- Awesome Tales
def aw(n,s,b,ta,sc,fc,st,*L,slope=-5,xr='',tc=None):
    x=(';xr='+xr) if xr else ''
    sx,sy_,sw,sh=map(int,s.split()); bx,by,bw,bh=map(int,b.split()); b=f'{bx} {by} {bw} {bh-12}'; tx,ty,tw,th=map(int,ta.split()); ta=f'{tx} {ty+1} {tw} {th-3}'
    cover('awesometales'+n,t(TBI,s,sc,'','İNANILMAZ',f'mx=1.6;pl;tol=95;sy={slope*0.7};eb={sx-6} {sy_-14} 236 {sh+22};em=0'),t(LG,b,fc,st,'HARİKA',f'mx=1.7;{'pl;' if n in ('1','2','43','6','7') else ''}sy={slope};tol=78;dil={7 if n in ('1','2') else 15};ec={fc};em=0;eb={bx-10} {by-16} {bw+20} {bh+26}'+x),t(LG,ta,tc or fc,'','ÖYKÜLER','mx=1.5;em=6;tol=85'),'s|34 128 66 66','s|322 138 50 38',*L)
aw('1','38 16 180 20','36 44 340 84','290 112 74 18','2fb89a','f3ead6','2fa890,1.6',t(BA,'38 371 142 18','f3ead6','101010,1','BİLİM ÇILDIRDI!!'),t(CR,'78 400 132 46','b3201c','0a0a0a,1.5','BEYNİM','tol=70;em=8'),t(BA,'222 426 122 20','f3ead6','0a0a0a,1','VE BEN...','eb=74 424 270 24'),t(YT,'112 459 170 18','e6dcc4','','Çarpık bir aşk öyküsü','tol=80'),tc='2fa890')
aw('10','28 4 160 16','70 20 276 72','312 84 66 16','2a2622','f8f0e4','c81e1a,1.8',t(OS,'24 466 356 28','fbf2dc','b3261c,1.2','DEV BÖCEKLER İSTİLADA','tol=70;em=6'),slope=-14,tc='c81e1a')
aw('12','42 17 170 18','40 42 330 84','286 114 68 18','f0f4ea','f8f0e4','6e1410,1.8',t(BA,'40 372 134 24','ffffff','6e2018,1.4','KÖPEĞİM VARSA'),t(BA,'30 399 160 24','ffffff','6e2018,1.4','YOLA ÇIKARIM!'))
aw('121','46 20 164 18','36 42 332 84','284 114 72 18','a32a1c','a01c14','e8c8a4,1.4',t(BA,'44 362 152 21','f6e6d4','7a1a12,1.2','RADYASYONLULARIN'),t(BA,'60 387 122 21','f6e6d4','7a1a12,1.2','YÜKSELİŞİ'))
aw('13','42 18 170 20','38 46 326 78','286 114 72 16','e8d8c4','f6e6cc','b01c14,1.6',t(BA,'48 446 322 26','f6e6cc','8c1610,1.6','YANMIŞLARIN LANETİ!','tol=80'))
aw('2','28 8 168 20','26 32 356 78','290 104 76 16','d4572a','d8421a','f0c050,1.2',t(BA,'100 475 222 19','b01c18','','YILDIZ NİŞANCI','tol=90;xr=0 0 1 1'),xr='263 56 29 90/308 70 48 42/200 100 50 50')
aw('3','34 12 170 20','30 32 354 80','292 103 76 16','d4572a','e2481c','f0c050,1.2',t(BA,'-78 349 268 22','f2e23a','141008,1.4','METAL ADAMLARIN SALDIRISI','r=-90;eb=38 222 32 276;tol=90'))
aw('4','32 20 176 18','32 42 342 84','286 113 74 18','f0dcc0','f6ead8','c01c18,1.8',t(LG,'62 461 282 21','ecdcc0','','ZETAN İSTİLASI','tol=95;mx=1.6'))
aw('41','24 8 180 16','28 30 344 80','304 102 66 14','ecd6a2','f0dcaa','7a2c18,1.4',t(BA,'16 461 366 24','f4e4c4','3a160c,1.5','ÇILGIN RUS’UN İNTİKAMI','tol=80'))
aw('43','34 16 176 20','32 40 356 82','290 112 72 16','f0d0a8','ee7a1c','f4d060,1.6',t(BA,'32 443 190 13','efe6d6','','ARABALI SİNEMADA YARIM KALAN AŞK...','tol=90'),t(BA,'76 462 284 22','efe6d6','141018,1.2','“MUTANTLARIN YÜKSELİŞİ!”','tol=80'))
aw('6','42 16 172 18','50 36 312 76','280 102 72 16','8c1c18','d8202a','3a0c10,1.4',t(CR,'32 451 350 26','f4ead0','3a2a14,1.4','BALIK ADAMLARIN SALDIRISI','tol=80'))
aw('7','42 14 172 16','44 30 318 76','280 94 70 16','e8e0c8','f07c1c','4c9a34,1.8',t(BA,'44 443 132 15','f0b838','7a2a10,1','DERİN DENİZ DEHŞETİ!','tol=80'),t(BA,'74 475 256 19','f07a30','3a1430,1','“UĞURSUZ DENİZ ÜRÜNÜ SALDIRDI!!”','tol=80'))
aw('8','40 16 172 20','58 42 292 74','284 104 72 18','f0dcc0','f8ecd8','b01c18,1.6',t(BA,'34 454 338 20','f2e8dc','','ZAMANI DURDURABİLEN ADAM','tol=95'))
aw('9','48 4 160 18','46 28 308 76','284 100 78 18','d4482a','dc3a1c','1c1410,1.8',t(BA,'34 413 200 17','f4f0ea','141414,1.2','MAYMUNLAR ÇILDIRINCA!!!','tol=70'),t(BA,'34 463 40 20','f4f0ea','141414,1.2','“BİR','tol=70;eb=34 458 44 30'),t(BA,'80 460 76 25','d42a30','f8c8c8,1.4','GORİL','tol=80'),t(BA,'164 463 214 20','f4f0ea','141414,1.2','DEVRİYE ARABAMI YEDİ!”','tol=70'))
# --- Live & Love
def ll(n,box,font,fill,st,*L,opt='',**k): cover('liveandlove'+n,t(font,box,fill,st,'Yaşam ve Aşk',('' if n in('5','10') else 'pl;')+'mx=1.5;tol=95;em=8;'+opt),*L,**k)
ll('1','54 34 304 58','oleoscript-700','f2dc2c','',t(CB,'318 126 58 13','ffffff','','Sayı #1','tol=80'),t(KA,'176 241 182 20','ffffff','','Muhteşem İlk Sayı:','tol=85;em=8'),t(KA,'204 268 114 23','ffffff','','Ömürlük','tol=85;em=8'),t(KA,'184 298 158 23','ffffff','','Dostluklar!','tol=85;em=8'))
ll('10','60 18 306 44','oleoscript-700','f4eee2','',t(CB,'42 103 112 9','f0b030','','KİMLERİN GELDİĞİNE','tol=110;sy=-6;em=7'),t(CB,'50 116 104 9','f0b030','','İNANAMAYACAKSINIZ!','tol=110;sy=-6;em=6'),t(LG,'38 448 342 30','f6f0e4','2a1c10,1.6','ADAMI NÜKLEYİN!','tol=70;mx=1.6'),t(CB,'50 484 306 10','f4ecd8','','ÜLKEYİ KASIP KAVURAN SAPKIN FESTİVAL','tol=110'))
ll('12','52 36 310 44',TI,'2c1410','',t(BV,'58 461 282 22','f0922a','','YAĞLARDAN KURTULUN!','tol=150;fc=120a06'),t(CB,'104 487 198 7','f0a040','','KARŞINIZDA “ENABLER 2000”','tol=190;em=2;fc=120a06'),t(CB,'62 496 276 7','f0a040','','ARTIK AYNI ANDA HEM YİYİP HEM SPOR YAPABİLİRSİNİZ!','tol=190;em=2;fc=120a06'))
ll('13','50 46 310 36',TI,'d8302a','',t(TR+'bd','52 475 298 19','d2502c','','SEKRETERLERİN GÖZDESİ','tol=95'))
ll('14','50 28 310 46',TI+'bd','0c0808','f4e8c8,1.2',t(TR+'bd','64 474 272 18','d8401c','','KONUŞARAK AYILIN','tol=95;em=6'),opt='fc=d8391a;eb=44 24 320 56;em=0')
ll('4','38 22 324 44','oleoscript-700','a8246c','',t(CB,'56 98 96 10','a02848','','On çocuk büyüttü,','tol=110;sy=-8;em=8'),t(CB,'52 112 110 10','a02848','','anlatacak kadar yaşadı!','tol=110;sy=-8;em=6'),t(OS,'38 473 346 26','2f4f93','','EVLİ ERKEKLERDEN TAVSİYELER','tol=90;xr=116 454 68 26'))
ll('5','46 14 326 48','oleoscript-700','e0281c','',t(RY,'16 310 170 40','eee8de','2c2a28,1.8','Dikkat!','ec=eee8de,2c2a28,55504a;tol=48;eb=14 302 174 58'),t(RY,'18 362 178 25','eee8de','2c2a28,1.4','Erkek Avcısı','ec=eee8de,2c2a28;tol=48'))
ll('6','40 18 330 48',TI,'f4ecdc','',t(KA,'40 457 332 30','f4f0e6','','Unutulmaz Bir Deneyim','tol=85;sy=-3'))
ll('9','54 34 308 44',TI,'1c1414','',t('macondo-400','44 432 326 34','2a1614','','Bir Robotla Evlendim!','tol=95;mx=1.5'))
# --- Cerrahi Dergisi
def mj(n,box,*L): cover('msj'+n,t(TI,box,'efe4cc','','CERRAHİ DERGİSİ','pl;mx=1.4;tol=95;em=6'),*L)
RED='fbf4e8'
mj('12','36 40 326 34',t(VB,'54 419 304 13',RED,'','ŞİMDİ ÖDE, SONRA İYİLEŞ!!','tol=120;em=2'),t(AR,'74 436 262 7',RED,'','SİGORTA SKANDALI TIP DÜNYASINI SARSIYOR','tol=130;em=2'))
mj('13','52 40 312 34',t(TI,'70 481 272 16',RED,'','GIDIK KEMİĞİNİZİ BULUN','tol=110;em=3'),t(CA,'172 155 108 6','3a3230','','humerusun iç epikondili','tol=140;em=2;eb=168 152 118 13'),t(TI,'212 144 36 8','2a2422','','Şekil 43','tol=150;em=0;eb=206 141 50 14'))
mj('15','52 44 300 36',t(VB,'76 468 266 14','f6efe2','','YARA İZLERİ HAVALIDIR!','tol=100;em=4'))
mj('16','54 48 298 28',t(TR,'22 346 142 21','f2f0ea','','Acil Hemşireleri','tol=80;mn=.5'),t(TR,'22 382 142 21','f2f0ea','','İtiraf Ediyor','tol=80;eb=20 380 158 28;mn=.5'))
mj('3','46 46 318 30',t(TI,'46 469 316 21','dce8ea','','MUTLU UYKULAR ÖZEL SAYISI','tol=95;em=5'))
mj('4','56 48 296 28',t(BO,'36 434 330 38','176a72','e4f4ee,2','DOKTORCULUK OYNAYALIM!','ec=176a72,e4f4ee;tol=70;em=6'))
mj('5','48 52 316 30',t(TI,'42 472 322 15','c8282c','','KİMYASALLARLA DAHA İYİ YAŞAM','tol=95'))
mj('8','54 52 302 28',t(TB,'52 441 314 20','f0e8dc','','KRİYO TEKNOLOJİSİ:','tol=95'),t(TB,'108 473 200 15','f0e8dc','','SIĞINAK MI, MEZAR MI?','tol=95'))
mj('9','46 44 320 34',t(TB,'28 123 124 10','22304c','','ROBOTLARIN','al=l;tol=80;em=5'),t(TB,'28 139 124 10','22304c','','ANNELİK İÇGÜDÜSÜ','al=l;tol=80;em=5'),t(TB,'28 155 124 10','22304c','','OLABİLİR Mİ?','al=l;tol=80;em=5'),t(TB,'70 458 272 22','f8f0e8','','ROBOTLAR BÜYÜTTÜ','tol=110;em=4'))
# --- Ahsap Citler
def pf(n,c,ic,*L): cover('picketfences'+n,'s|0 164 400 290','x|30 170 52 20',t(SK,'70 28 254 60',c,'','Ahşap','tol=95;dil=12;fc=fcf8f2;mx=1.3;eb=60 20 296 148'),t(SK,'74 104 270 60',c,'','Çitler','n;mx=1.3'),t(KA,'302 '+('182' if n=='1' else '173')+' 66 13',ic,'','Sayı #'+n,'tol=170;dil=3;fc=fcf8f2;eb=292 170 88 '+('27' if n=='1' else '18')+';em=0'),*L)
B=lambda y,w,s:t('segoesc',f'18 {y} {w} 10','3a3a34','',s,'al=l;tol=95;em=3;mn=.5')
pf('1','8d9c2f','6a7a2c',t(KA,'62 232 262 26','16160f','','Yarının Evi...','tol=70;em=8'),t(KA,'256 434 116 30','16160f','','...Bugün!','tol=80;em=8'),B(416,100,'-Çok Katlı Konfor!'),B(433,150,'-Rahat Yaşam İçin Modern Aletler!'),B(450,178,'-İçte ve Dışta Nükleer Yerden Isıtma!'),B(466,114,'-Market Ayıklama Kanalları!'),B(483,86,'-Kendini Dolduran Bar!'))
pf('2','d277b8','8a2a6a',t(CH,'84 459 234 28','d070b8','','Modern Mutfak!','tol=90'))
pf('3','b89a35','8a5a24',t(KA,'84 460 246 28','8a4a30','','Temel Yenilikler!','tol=90'))
pf('4','b3201c','3a6a34',t(SK,'36 455 344 32','4a7a1c','','Modern Çim Bakımı!','tol=85'))
pf('5','8fa6c4','6a8a5c',t(SK,'68 456 274 32','90a8c8','','Eve Hoş Geldiniz!','tol=70'))
# --- Tabu Dovmeler
def tt(n,no,*L,tc='f3ece0'): cover('tabootattoos'+n,t(AB,'62 18 13 80',tc,'','T','tol=100;em=4;eb=60 14 16 88;n'),'e|60 14 17 87|'+tc+'|100|4|0b0807',*[t(AB,f'62 {18+i*21} 13 17',tc,'',c,'pl;n;mx=1.4;mn=.4') for i,c in enumerate('TABU')],t(AB,'88 25 284 72','f8f2ea','','DÖVMELER','pl;fc=0b0807;mx=1.7;mn=.45;tol=100;em=7;eb=84 20 294 81'),t(TR,'22 151 60 13','f0eee8','',no,'tol=95;em=0;eb=20 '+('134' if n in('12','16') else '146')+' 67 '+('34' if n in('12','16') else '24')),*L)
for i in '2356': tt(i,'Sayı '+i)
tt('1','Sayı 1'); tt('8','Sayı 8')
O=[x for x in O if '|T|tol=100;em=4;eb=60' not in x]
tt('4','Sayı 4',t('segoeprb','152 230 118 32','1c1410','','KÖTÜ','sy=-8;tol=60;em=3;ec=1c1410;dil=3;eb=146 226 128 44'),t('segoeprb','120 283 152 34','1c1410','','ŞANS','sy=22;tol=60;ec=1c1410;dil=3;eb=112 276 170 78;mx=1.6'))
tt('7','Şanslı 7',t(UL,'92 426 226 40','14100e','','1 TANE DAHA','tol=80;mn=.4'))
tt('10','Sayı 10',t(PM,'130 206 46 28','1a1614','','GAK!','tol=80;sy=-6'),t(TBI,'42 446 330 36','14100e','','KARTAL YUVASI','tol=80;sk=.15'))
tt('12','Sayı 12',t(AR,'34 477 186 14','f6e8e0','','KURUKAFALAR HAVALI!!','tol=110;em=3'))
tt('16','Sayı 16','x|146 84 70 40',tc='c8402a')
O=[x for x in O if '|T|tol=100;em=4;eb=60' not in x]
# --- Junktown
def jt(n,*L): cover('junktown'+n,'e|28 10 340 118|c9bfa8,a89c84,8a7e68,ddd2ba|42|5',t(PM,'52 24 230 32','c9bfa8','','JUNKTOWN’LI','n;sy=-8;mx=1.5'),t(PM,'84 64 268 24','c9bfa8','','KURU ET SATICISININ','n;sy=-5'),t(PM,'196 98 152 22','c9bfa8','','ÖYKÜLERİ','n;sy=-4'),*L,o='pe=0')
K='2c241e'
J=lambda box,s,o='':t(PM,box,K,'',s,'tol=72;dil=5;em=6;'+o)
jt('1',J('48 418 322 19','BAŞARILI BİR SATIŞ'),J('70 449 272 24','TEZGÂHI NASIL KURULUR'),J('115 218 32 15','ET','sy=-5;em=1'),J('254 207 46 11','LEZİZ','sy=-3;em=1;tol=60'),J('214 326 68 17','KURU ET','em=1;sy=-3'),J('72 313 32 12','UCUZ','em=1;sy=-8;tol=60'),J('306 313 34 12','DÜKKÂN','em=1;sy=8;tol=60;mn=.4'))
jt('2',J('62 379 288 34','KAPİTALİZM','eb=60 372 294 46;em=3'),J('190 444 154 32','VE SEN'))
jt('3',J('106 384 190 22','PAZARLIK','mx=1.6'),J('72 426 270 34','SANATI','mx=1.6'))
jt('4',J('50 400 306 28','ÇOCUK İŞÇİLİĞİNİN'),J('50 446 308 28','FAYDALARI','mx=1.6'),J('238 182 46 11','KURU','em=2;tol=60;sy=5'),J('238 200 52 12','ET AL','em=2;tol=60;sy=5'))
jt('5',J('52 406 306 20','İŞİNİZİ','mx=1.7'),J('60 443 270 26','YOLA TAŞIYIN'))
jt('6',J('80 404 236 23','ZENGİNLİĞİN','eb=94 400 208 30'),J('106 442 180 27','KEYFİ','mx=1.6'))
jt('7',J('76 402 262 23','ANNEMİ','mx=1.7'),J('74 437 256 25','NEDEN SATTIM'))
# --- Tesla
def te(n,box,c,*L): cover('tesla0'+n,t(CA,box,c,'','BİLİM DERGİSİ','mx=2.2;ls=26;tol=80;em=4'),*L)
te('1','72 99 264 10','eef0d8',t(CB,'86 442 236 21','f2e6a8','','DÜNYAYI ROBOTLAR MI','tol=85'),t(CB,'66 476 274 20','f2e6a8','','YÖNETECEK?','tol=85;mx=1.2'))
te('2','74 97 260 10','d0dca0','e|60 92 290 20|9aa878,b8c890,d0dca0|60',t(CB,'38 468 340 20','c6e86a','','SAHİ, PLAZMA NEDİR?','tol=90;mx=1.25'))
te('3','74 97 260 10','f8f0e8',t(CA,'354 121 32 8','2c2422','','SAYI 3','tol=110;em=2'),t(TR+'bd','70 432 286 22','c81c18','','BEBEKLER İÇİN','tol=95'),t(TR+'bd','108 469 208 17','c81c18','','ROKET BİLİMİ','tol=95'))
te('4','92 84 222 10','f4f0e4',t(OS,'22 111 28 11','14200c','','Sayı','tol=70;em=2'),t(OS,'34 200 98 18','f8f8f4','1c2428,1','Yarının','tol=60;em=6'),t(OS,'24 226 120 14','f8f8f4','1c2428,1','teknolojisi, bugünün','tol=60;em=5'),t(OS,'22 248 126 19','f8f8f4','1c2428,1','süper askerleri için.','tol=60;em=6'),t(OS,'76 461 260 30','fbf6ee','3a1008,1.4','Maceraya Fırlayın!','tol=80;sk=.2;em=4'))
te('5','92 85 222 10','eef2f2',t(OS,'32 111 22 10','f4f4f4','','Sayı','tol=70;em=2'),t(BA,'32 459 336 20','fbf6ee','3a1a08,1.2','DEV SÜPER SİLAHLAR!','tol=90;em=4'))
te('6','88 81 222 9','4c9a5c',t(CB,'34 470 344 16','f0f2e4','','GEKOLAR VE GAMA RADYASYONU','tol=95'),t(CB,'106 492 200 9','f0f2e4','','UZUN YAŞAMIN SIRRI MI?','tol=100;em=4'))
te('7','70 96 262 10','f8f0e8',t(AR,'18 132 140 11','1a1a10','','DÜNYADA İLK!!','tol=150;em=3;fc=dcd01c'),t(BC,'22 462 346 26','f6f2ec','2a2a2a,1.4','ABD ORDUSU UZAYA GİDİYOR','tol=60;em=5'))
te('8','70 96 262 10','f8f0e8',t(TB,'98 442 212 22','f8c030','b02010,1','10 LİSTE BAŞI ŞARKI!!!','tol=95;em=5;eb=116 438 182 30'),t(TB,'112 472 196 7','f0a030','','“KARBÜRATÖR KALP KIRIĞI” DAHİL','tol=150;em=3;fc=140c0a'),t(AR,'86 490 234 7','f4f0ea','','ROCK-O-BOT ÜLKEYİ KASIP KAVURUYOR!!','tol=130;em=2'))
te('9','92 84 222 10','f0e4d4',t(OS,'26 112 26 9','241408','','Sayı','tol=95;em=3;fc=dc6418'),t(VB,'22 458 258 16','181410','','SAVAŞIN GELECEĞİ Mİ?','tol=150;em=3;fc=ecb818'),t(CB,'56 494 300 9','f0ece4','','ORDU, PİYADE ZIRHI PROTOTİPİNİ TANITTI','tol=110;em=4'))
# --- Cilingirler
def tu(n,c,date,*L): cover('tumblerstoday'+n,t(CA,'20 23 218 10',c,'',date,'tol=95;em=4;al=l'),t(BV,'30 50 344 32','fbf6ee',c+',1.8','GÜNÜMÜZ ÇİLİNGİRLERİ',f'ec=fbf6ee,{c};tol=70;em=6;eb=24 42 356 48;mn=.45'),t(CB,'296 95 80 9',c,'','DERGİSİ','tol=100;em=4;ls=20'),*L)
H=lambda box,s,o='':t('segoeprb',box,'1a1614','',s,'tol=125;em=7;dil=5;'+o)
tu('1','4c3482','CİLT 64, SAYI 1 (OCAK 2077)',H('128 156 180 26','Saç tokası','sy=-8'),H('212 198 166 22','maymuncuktan','sy=-6'),H('246 244 142 16','daha mı etkili?','sy=-2'))
tu('2','6a6428','CİLT 64, SAYI 2 (NİSAN 2077)',H('32 152 140 21','Bir Ev','sy=-2'),H('32 194 232 26','Hırsızının İtirafları','sy=2'))
tu('3','8c4034','CİLT 64, SAYI 3 (TEMMUZ 2077)',H('182 154 182 24','Her Kilidi','sy=2'),H('204 200 162 22','5 Saniyede','sy=2'),H('298 248 58 22','Açın!',''))
tu('5','4c5c20','CİLT 63, SAYI 4 (KASIM 2076)',H('26 152 170 24','Maymuncuğun','sy=2'),H('130 194 190 24','Sırları Ortaya','sy=2'),H('68 248 112 24','Çıktı!',''))
# --- Durdurulamazlar
def un(n,c,ch,*L): cover('unstoppables'+n,'e|28 14 60 40|e8a020,d08018,7a3a10|80|5',t(LG,'70 38 304 42',c,'140c08,3','DURDURULAMAZLAR!',f'pl;ec={c},140c08;tol=70;em=5;eb='+('28 18 364 72' if n in('mantaray','uxron') else '68 22 324 68')+';mn=.4'),*( [t(OS,ch,'1c1814','','UCUZ!','tol=120;em=2;fc='+{'mantaray':'8a7088','uxron':'7aa0b4'}.get(n,'f0ece4'))] if ch else []),*L)
un('brainwash','f3ea2e','30 145 28 9',t(CB,'50 179 82 7','1a1614','','KAHRAMANLARIMIZ','tol=150;em=2;fc=f0ece4'),t(CR,'28 326 108 13','e84028','','DR. BEYİNYIKAR','tol=100'),t(OS,'78 384 28 11','f8e040','','ÖL!','tol=80;em=3'),t(CB,'92 478 66 7','1a1614','','VE ORDUSU:','tol=150;em=2;fc=f0ece4'),t(CR,'168 463 204 27','e03020','','KELLE-PİTALİSTLER!','tol=85;em=8'))
un('grognak','f0a51e','30 141 28 9',t(BA,'218 331 146 12','f8f4ea','140c08,1','RAGNARÖK’ÜN ESİRİ!','tol=85'),t(BA,'196 347 188 11','f4e4d8','140c08,1','DURDURULAMAZI KİM DURDURUR?','ec=f8f4ea,d83a20;tol=85'))
un('mantaray','f0a51e','44 147 34 9',t(CR,'166 383 214 32','e02820','200808,1.2','KOMÜNİ-KAZE','tol=85;sy=-8;mx=1.5'),t(BA,'186 437 190 24','f0b428','200c08,1.2','MANTA MAN’E KARŞI','tol=85;sy=-6;eb=196 414 182 52'))
un('pterror','f0a51e','30 141 28 9',t(BA,'166 451 212 14','f0a8b0','7a1430,1','DEHŞETODAKTİLLERİN','tol=95'),t(BA,'178 470 196 15','f0a8b0','7a1430,1','BOYUTUNDA TUTSAK!','tol=95'))
un('uxron','f0a51e','44 147 34 9',t(BA,'226 376 140 28','c8f080','2c2440,1.6','UX-RON','tol=70;sy=-8;eb=204 366 176 50;ec=c8f080,f4e8b0,2c2440'),t(BA,'226 416 146 26','f4e8a0','2c2440,1.4','GALAKSİSİNİ GEZİN!','tol=70;sy=-6;ec=c8f080,f4e8b0,2c2440;eb=250 410 134 40;mn=.5'))
# --- Gizli Operasyonlar
Kc='3a332a'
def co(n,*L): cover('uscovertops'+n,t(BC,'40 77 334 10',Kc,'','ABD GİZLİ OPERASYONLAR EL KİTABI','tol=70;dil=4;em=3;ls=22;mx=1.8'),t(BC,'112 465 188 8',Kc,'','ORDU BAKANLIĞI KARARGÂHI','tol=70;em=3'),t(BC,'142 484 126 7',Kc,'','YALNIZCA YETKİLİLER İÇİN','tol=70;em=3'),*[t(BC,b,Kc,'',s,'tol=74;dil=5;em=5') for b,s in L],o='pe=0')
co('01',('70 186 270 38','KARANLIKTA'),('98 242 216 38','ISLIK ÇALMAK')); co('02',('144 186 124 38','ŞEHİR'),('86 242 242 38','KAMUFLAJI')); co('03',('112 186 188 38','YÜZ BOYASI'),('66 242 282 38','TEMELLERİ'))
co('04',('40 188 332 36','ARADIĞINIZ ASKERLER'),('38 243 338 36','BUNLAR DEĞİL')); co('05',('112 186 190 38','KİM VAR'),('142 242 128 38','ORADA?')); co('06',('86 160 240 37','GICIRDAYAN'),('86 215 240 37','DÖŞEME,'),('74 272 264 37','ANİ ÖLÜM'))
co('07',('42 186 330 38','KOMÜNİSTLERİ'),('56 242 300 38','GAFİL AVLAMAK')); co('08',('92 170 230 30','ÇALI, KUTU VE'),('100 219 212 30','ARI KOVANI'),('42 265 330 30','KAMUFLAJ ÖZEL SAYISI')); co('09',('92 190 228 36','SİYAH DAHA'),('90 247 236 36','ÇOK YAKIŞIR'))
co('10',('112 156 186 37','LALELERİN'),('116 213 176 37','ARASINDAN'),('80 270 246 37','PARMAK UCUNDA'))
# --- Corak Toprak
W='2a2036'
def Dn(cx,cy,l,h,r,s,o=''): return f'e|{cx-l/2-1} {cy-h/2-1} {l+2} {h+2}|40383c,2c2a40,1a1820,5a5058,6a5f66|75|3||{r}',t(PM,f'{cx-l/2} {cy-h/2} {l} {h}',W,'',s,f'n;mn=.4;mx=1.3;r={r}'+o)
def I(box,s,o='',st=''): return t(PM,box,W,W+(',0.9' if int(box.split()[3])>=20 else ',0.45'),s,'tol=85;dil=5;em=6;'+o)
def Ou(box,s,o=''): return t(PM,box,'-',W+',1.3',s,'tol=85;dil=5;em=8;mx=1.6;'+o)
def ws(n,a,b,*L): cover('wastelandsurvival'+n,I(a,'ÇÖLHİSAR’DA','mx=1.5;em=10'),*(b if isinstance(b,list) else [I(b,'SAĞ KALMA REHBERİ')]),*L,o='pe=0')
ws('01','64 36 288 28','62 72 242 17',Ou('92 380 236 30','ÇÖLHİSAR’DA'),Ou('72 428 276 30','ÇİFTÇİLİK'),I('106 468 158 12','İLK SAYI'))
ws('02','56 26 192 22',[I('76 52 126 13','SAĞ KALMA','sy=6'),I('88 76 78 13','REHBERİ')],I('44 114 64 9','SAYI #2','em=3'),I('74 393 210 32','BÖCEK','mx=1.6'),I('98 436 210 17','KOVUCU','mx=1.6'),I('106 464 158 25','ÖZEL SAYISI'),I('38 448 42 13','ÖL!!','em=4'),I('330 392 34 10','NEFRET','em=3;eb=328 388 42 30'),I('322 458 38 12','ÖLÜN!','em=3;eb=318 452 50 38'),'l|213.6 146 224.9 165 236 189 247.4 214 254 232.5 254.9 247.5|3a2c3c|1.1',*Dn(203,166,25,14,-20,'GEBER'),*Dn(213.5,179.5,30,12,-18,'BÖCEK'),*Dn(226,205,34,21,-15,'ÖL'),*Dn(234,233,38,8,-18,'ÖLÜ'),*Dn(242,241,22,6,-17,'BÖCEK'))
ws('03','66 28 264 23','58 68 278 16',I('88 100 100 9','SAYI #3','em=3'),I('316 142 40 9','NEDEN','em=0;eb=310 134 52 38;tol=135'),I('316 156 40 10','BEN?!','n'),I('126 407 162 17','RADYASYON','em=3'),I('146 433 118 14','HASTALIĞININ','em=3'),I('116 460 180 15','İYİ YANLARI','em=3;eb=114 458 238 19'))
ws('04','190 46 186 24',[I('194 82 160 18','SAĞ KALMA'),I('208 114 100 18','REHBERİ')],I('88 396 214 26','HURDALIK','eb=38 392 268 34'),I('54 434 280 17','EV DEKORASYONU'),I('210 465 102 16','REHBERİ'))
ws('05','82 20 242 20','66 51 256 15',I('50 86 70 9','SAYI #5','em=3'),Ou('60 412 290 27','ELMASŞEHİR'),Ou('90 462 240 27','REHBERİ','eb=46 458 330 34'))
ws('06','62 33 288 28',[I('52 69 122 14','SAĞ KALMA'),I('112 85 72 13','REHBERİ')],I('66 412 296 25','COMMONWEALTH'),I('78 447 166 20','KUPON','mx=1.7'),I('126 470 218 21','ŞÖLENİ'),*Dn(109,148,38,9,-55,'1 KAPAK'),*Dn(123.5,149,55,9,-55,'İÇKİ İNDİRİMİ'),*Dn(92,215,34,10,-28,'1 KAPAK'),*Dn(101.5,222,48,10,-29,'ET İNDİRİMİ'),*Dn(144,255,38,8,-11,'1 KAPAK'),*Dn(146,264,28,7,-11,'İNDİRİM'))
ws('07','62 14 274 23','88 51 212 13',I('58 448 298 18','HORTLAKLAR İÇİN'),I('94 482 216 16','SU AEROBİĞİ'))
ws('08','84 18 230 17','58 47 296 16',I('62 407 290 25','KENDİNİ SAVUNMA'),I('124 455 170 28','SIRLARI'),*Dn(343.5,337,36,13,20,'STİLİ'))
ws('09','74 22 266 20','66 51 254 12',I('94 396 222 27','ÇÖLHİSAR’DA'),I('112 440 168 36','AVCILIK','eb=108 430 176 56'))
open(sp+'\\kapakis\\kapaklar.txt','w',encoding='utf-8').write('\n'.join(O)); print(sum(x[0]=='@' for x in O),'kapak',len(O))
