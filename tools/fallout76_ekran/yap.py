import os,sys,json; sys.path.insert(0,os.environ['SPD']); from yamaswf import *
P=json.load(open(sp+'\\magaza.json',encoding='utf-8'))
for n in(500,1000,2000,4000): P[f'{n} Atoms']=f'{n} Atom'
for n in(100,400,1000): P[f'+{n} Bonus!']=f'+{n} Bonus!'
P.update({'Fallout 1st (Steam): 1-Month Membership':'Fallout 1st (Steam): 1 Aylık Üyelik','Fallout 1st (Steam): 12-Month Membership':'Fallout 1st (Steam): 12 Aylık Üyelik','Fallout 1st: 1-Month Membership':'Fallout 1st: 1 Aylık Üyelik','Fallout 1st: 12-Month Membership':'Fallout 1st: 12 Aylık Üyelik'})
for l in open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'sunucu_yazilari.txt'),encoding='utf-8-sig'):
    if '\t' in l and not l.startswith('#'): x,y=l.rstrip('\r\n').split('\t'); P[x]=y
ETIKET={'NEW':'YENİ','FREE':'ÜCRETSİZ','TRIAL':'DENEME','POPULAR':'POPÜLER','LEAVING IN':'BİTİYOR:','YOUR PRICE':'FİYATINIZ','ADDITIONAL ITEMS':'EK EŞYALAR','LIMITEDEDITION':'SINIRLI SÜRE'}
os.makedirs(sp+'\\swf76\\yeni',exist_ok=True)
a,m=patch('atomicshopmenu',P,[(590,153),(590,299),(1069,99),(1069,119),(1069,139),(644,759),(644,2749),(644,2902),(644,2919),(645,62),(645,101),(1090,1288),(1090,3147),(1133,824),(1585,26),(1585,84)],sp+'\\swf76\\yeni\\atomicshopmenu.swf',ETIKET)
k=[q for q,_,_ in a.dis(a.bodies[1133]['code'])][:1]
bad=0; import random; X=[(e,t) for e,t in P.items() if e.strip() and not e.startswith('$')]; random.seed(1)
for e,t in random.sample(X,250):
    r=run(a,m,e); w=t.strip().replace('\r','')
    if r!=w and not e.isupper(): bad+=1; print(repr(e[:60]),repr(r[:60]),repr(w[:60])) if bad<5 else 0
print('sample 250, different',bad)
for s in ['No Mic',"LET'S COOK!",'CANDY CANE VELVET ROPES','Unknown Thing','$KEY','','500 ATOMS',None,'New unknown text!\r\n\r\n- C.A.M.P. ITEMS APPEAR WHILE IN C.A.M.P. MODE. - ']: print(repr(s),'=>',repr(run(a,m,s)))
b,m2=patch('mainmenu',P,[(458,140),(458,151)],sp+'\\swf76\\yeni\\mainmenu.swf'); print(run(b,m2,'Happy Holidays!'))
for q in(458,): print([x for x in b.dis(b.bodies[q]['code']) if x[1] in('callproperty','setproperty')])
