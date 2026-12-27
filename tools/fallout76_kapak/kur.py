import os,shutil,struct,glob,subprocess,hashlib
sp=os.environ['SPD']+'\\kapakis\\'
p=subprocess.run(['tasklist'],capture_output=True,text=True,errors='ignore').stdout.lower()
assert 'fallout76' not in p and 'fo76ini' not in p,'oyun acik'
A=os.environ['LOCALAPPDATA']+'\\AetherTranslatorTR\\Performans\\Fallout76\\'
R=[A+'turkce\\kapak',r'C:\Program Files (x86)\Steam\steamapps\common\Fallout76\Mods\AetherTR_Kapaklar']
old=glob.glob(R[0]+'\\**\\*.dds',recursive=True)
b=open(old[0],'rb').read(); print('eski bicim',b[84:88],struct.unpack('<I',b[128:132]))
raw=glob.glob(sp+'ing\\*_d.raw'); print('orijinal basi',open(raw[0],'rb').read(8))
Y=A+'yedek_kapak_eski'
if not os.path.exists(Y): shutil.copytree(R[0],Y)
S={'awesometales':'awesometales','liveandlove':'liveandlove','msj':'massachusettssurgicaljournal','picketfences':'picketfences','tabootattoos':'tabootattoos','junktown':'talesofjunktown','tesla':'tesla','tumblerstoday':'tumblerstoday','unstoppables':'unstoppables','uscovertops':'uscovertops','wastelandsurvival':'wastelandsurvivalguide'}
n=0;yeni=[]
for f in glob.glob(sp+'cikti\\*_d.hi.dds'):
    nm=os.path.basename(f)[:-len('_d.hi.dds')]; s=[v for k,v in S.items() if nm.startswith(k)][0]
    for r in R:
        for d,e in (('comicsandmagazineshighres','hi'),('comicsandmagazines','lo')):
            t=f'{r}\\textures\\props\\{d}\\{s}\\{nm}_d.dds'
            assert os.path.isdir(os.path.dirname(t)),t
            if not os.path.exists(t): yeni.append(d[-7:]+'/'+nm)
            src=f[:-6]+e+'.dds'; shutil.copyfile(src,t); assert open(src,'rb').read()==open(t,'rb').read(); n+=1
print(n,'dosya; yeni:',sorted(set(yeni)))
ns={os.path.basename(f)[:-9] for f in glob.glob(sp+'cikti\\*_d.hi.dds')}
print('elimizde olmayan eski:',sorted({os.path.basename(f) for f in old if os.path.basename(f)[:-6] not in ns}))
