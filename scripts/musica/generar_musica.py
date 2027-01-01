# Música de NeonStrike2D generada por código (issue #349). Uso: python3 gen.py [pista ...]
import sys,subprocess,os,numpy as np
from scipy.signal import butter,sosfilt,fftconvolve,resample_poly
from scipy.io import wavfile
SR=44100; os.makedirs("out",exist_ok=True)
f=lambda m:440*2**((m-69)/12)
def filt(x,fc,k="low",o=4): return sosfilt(butter(o,fc,k,fs=SR,output="sos"),x)
def saw(fr,n,ph=0.):
    dt=fr/SR; p=(ph+dt*np.arange(n))%1; y=2*p-1
    a=p<dt; t=p[a]/dt; y[a]-=t+t-t*t-1
    b=p>1-dt; t=(p[b]-1)/dt; y[b]-=t*t+t+t+1
    return y
def env(n,a,d,s=0.,r=.005):
    t=np.arange(n)/SR; e=np.where(t<a,t/a,s+(1-s)*np.exp(-(t-a)/d)); k=min(n,int(r*SR)); e[-k:]*=np.linspace(1,0,k); return e
def add(buf,x,t,g=1.):
    i=int(round(t*SR)); x=x[:max(0,len(buf)-i)]; buf[i:i+len(x)]+=x*g
def triad(root,scale):
    # triada de la escala sobre el grado del bajo, entre el do4 y el do5
    pcs=[(scale[0]+x)%12 for x in scale[1]]; i=pcs.index(root%12); out=[]
    for k in(0,2,4):
        m=60+pcs[(i+k)%7]; out.append(m)
    return sorted(out)
MODES={"menor":(0,2,3,5,7,8,10),"frigio":(0,1,3,5,7,8,10),"armonica":(0,2,3,5,7,8,11)}
BASS={"galope":[0,0,12,0,0,12,0,0,0,0,12,0,3,0,12,10],"octavas":[0,None,12,12]*4,"rodante":[None,0,0,0]*4,
      "motor":[0,0,0,12,0,0,0,12,0,0,0,12,0,12,10,7],"sincopa":[0,None,0,0,None,0,None,12,0,None,0,0,None,10,12,None]}
RITMO=[[3,3,2,3,3,2],[6,2,4,4],[3,3,3,3,4],[2,2,4,2,2,4],[4,4,3,3,2],[6,6,4]]

def make(name,style,bpm,key,mode,prog,bass,seed,bars=48):
    rng=np.random.default_rng(seed); B=60/bpm; S=B/4; N=int(bars*4*B*SR); L=N+SR*2; hard=style=="hardcore"
    scale=(key%12,MODES[mode]); pcs=sorted((key+x)%12 for x in MODES[mode]); sm=[m for m in range(66,92) if m%12 in pcs]
    prog=[min((r+d for d in(0,-1,1,-2,2) if (r+d)%12 in pcs),key=lambda x:abs(x-r)) for r in prog]   # bajo siempre dentro de la escala
    noise=lambda n:rng.normal(size=n)
    t=np.arange(int(.32*SR))/SR; k0=np.sin(2*np.pi*(48*t+(190/38)*(1-np.exp(-t*38))))*np.exp(-t*9); kick=np.tanh(k0*(2.6 if style!="industrial" else 5))+.35*filt(noise(len(t)),3000,"high")*np.exp(-t*260)
    t=np.arange(int(.3*SR))/SR; snare=np.tanh(2.2*(.9*filt(noise(len(t)),[900,9000],"band",2)*np.exp(-t*17)+.7*np.sin(2*np.pi*(185*t+6*(1-np.exp(-t*40))))*np.exp(-t*22)))
    def hat(d): n=int(d*4*SR); return filt(noise(n),7500,"high")*np.exp(-np.arange(n)/SR/d)
    hc,ho=hat(.022),hat(.09)
    t=np.arange(int(.35*SR))/SR; metal=sum(np.sin(2*np.pi*q*t+3*np.sin(2*np.pi*q*1.41*t)) for q in(311,523,787))*np.exp(-t*14)*.3
    n=int(2.2*SR); crash=filt(noise(n),4500,"high")*np.exp(-np.arange(n)/SR*2.2)
    def hk(root):
        n=int(B*SR*.97); t=np.arange(n)/SR; ph=2*np.pi*(f(root)*t+(260/30)*(1-np.exp(-t*30))+(900/220)*(1-np.exp(-t*220)))
        x=resample_poly(np.sin(ph)*(.25+.75*np.exp(-t*5)),4,1); x=np.tanh(x*7); x=filt(x,850,"low",1)*1.6+x*.25
        x=np.clip((np.tanh(x*3+.25)-np.tanh(.25))*1.5,-1,1); x=resample_poly(x,1,4)[:n]; x=np.tanh((x+.5*filt(x,[1500,4200],"band",2))*1.3)
        return x*np.minimum(1,(n-np.arange(n))/(.02*SR))+.4*filt(noise(n),4000,"high")*np.exp(-t*300)
    K={r:hk(r) for r in set(prog)} if hard else None
    dr,ba,ar,ld,pd=[np.zeros(L) for _ in range(5)]; duck=np.ones(L); dn=int(B*SR*.92); dk=1-.78*np.exp(-np.arange(dn)/SR/(.11 if hard else .085))
    # estructura: entrada, A, B, ruptura, A2, B2
    bk=bars//2-4; brk=lambda b:bk<=b<bk+4; arp=[0,1,2,3,2,1,3,2]; rng.shuffle(arp)
    # melodías: dos frases de dos compases sobre la escala, con notas del acorde en los tiempos fuertes
    def frase(hi):
        out=[]; idx=len(sm)//2+hi
        for b in(0,1):
            s=0
            for l in RITMO[rng.integers(len(RITMO))]:
                idx=int(np.clip(idx+rng.choice([-2,-1,-1,1,1,2,3]),2,len(sm)-3)); out.append((b*16+s,idx,l,s%8==0)); s+=l
        return out
    F=[frase(-1),frase(2),frase(0),frase(3)]; orden=[0,1,0,2,3,1,3,2]
    def lead(m,n):
        t=np.arange(n)/SR; vib=1+(.012 if hard else .004)*np.sin(2*np.pi*(7 if hard else 5.5)*t)*np.minimum(1,t*4); ph=np.cumsum(f(m)*vib)/SR
        if hard or style=="industrial":
            x=np.tanh(3*(2*(ph%1)-1)+2*np.sin(4*np.pi*ph)); w=np.abs(np.sin(np.pi*t/B))
            return np.tanh(2*(filt(x,[900,2200],"band",2)*(1-w)+filt(x,[2200,5200],"band",2)*w)+.35*x)*env(n,.004,.6,.7,.01)
        return np.tanh(.9*filt(sum(2*((ph*r+q)%1)-1 for r,q in((1,0),(1.008,.3),(.5,.1))),4200,"low",2)*env(n,.006,.5,.55,.02))
    for bar in range(bars):
        t0=bar*4*B; root=prog[bar%len(prog)]; q=brk(bar); on=bar>=(2 if hard else 4) and not q; c=triad(root,scale)
        if bar in(4,bk+4) or (bar%16==0 and bar and not q): add(dr,crash,t0,.3)
        if hard:
            if not q:
                for b in range(4):
                    add(dr,K[root],t0+b*B,.85); i=int((t0+b*B)*SR); duck[i:i+dn]=np.minimum(duck[i:i+dn],dk[:max(0,L-i)])
                    if on: add(dr,ho,t0+(b+.5)*B,.5)
                    if on and b in(1,3): add(dr,snare,t0+b*B,.5)
                if on:
                    for s in range(16): add(dr,hc,t0+s*S,.28)
                if bar%4==3:
                    k=int(S*SR)
                    for s in((13,14,15) if bar%8==3 else (10,12,13,14,15)): add(dr,K[root][:k]*np.linspace(1,0,k),t0+s*S,.6)
        else:
            four=style!="breaks"; ks=(0,4,8,12) if four else (0,6,10)
            if on or (2<=bar<4 and four):
                for s in ks:
                    add(dr,kick,t0+s*S,.95); i=int((t0+s*S)*SR); duck[i:i+dn]=np.minimum(duck[i:i+dn],dk[:max(0,L-i)])
            if on:
                for s in(4,12): add(dr,snare,t0+s*S,.62)
                for s in range(16): add(dr,hc,t0+s*S,.13+.07*(s%4==2))
                for b in range(4): add(dr,ho,t0+(b+.5)*B,.22)
                if not four:
                    for s in(7,9): add(dr,snare,t0+s*S,.2)
                if style=="industrial":
                    for s in(3,6,11,14): add(dr,metal,t0+s*S,.4)
                if bar%4==3:
                    for s in(12,13,14,15): add(dr,snare,t0+s*S,.22+.1*(s-12))
                elif bar%2 and four: add(dr,kick,t0+10*S,.7)
        if q and bar==bk+3:
            for s in range(16): add(dr,snare,t0+s*S,.12+.03*s)
        if not hard:
            for s,p in enumerate(BASS[bass]):
                if p is None: continue
                if p==3 and (root+3)%12 not in pcs: p=5
                if p==10 and (root+10)%12 not in pcs: p=7
                n=int(S*SR*.92); fr=f(root+p); x=.5*saw(fr,n)+.5*saw(fr*1.007,n,.3)+.3*np.sign(np.sin(np.pi*fr*np.arange(n)/SR)); op=(.35+.65*min(1,bar/8))*(.45 if q else 1)
                add(ba,np.tanh((4 if style=="industrial" else 2.4)*(filt(x,260)*env(n,.002,.2,.6)+filt(x,500+3800*op,"low",2)*env(n,.002,.07,.25)))*.5,t0+s*S)
        nt=[c[0],c[1],c[2],c[0]+12]
        if hard:
            if on:
                for s in((0,3,6,8,11,14) if bar//8%2 else (0,3,6,10,12,14)):
                    n=int(S*SR*1.8); x=sum(saw(f(m+k)*r,n,p) for m in c for k in(0,12) for r,p in((.994,.2),(1.006,.7))); add(ar,np.tanh(filt(x,5200,"low",2)*env(n,.002,.12)*.35),t0+s*S,.42)
        elif bar>=2:
            for s in range(16):
                n=int(S*SR*1.6); fr=f(nt[arp[s%8]]+12); add(ar,filt((saw(fr,n)+saw(fr*1.009,n,.5))*env(n,.002,.09),2800+1600*np.sin(bar*.7),"low",2),t0+s*S,.17)
        if q or not hard:
            n=int(4*B*SR)
            for m in c: add(pd,filt(sum(saw(f(m)*r,n,p) for r,p in((.993,.1),(1,.4),(1.006,.8))),3000 if q else 1500,"low",2)*env(n,.05,9,.8,.05),t0,.1 if q else .055)
        if bar>=8 and bar%2==0 and not q:
            for s,i,l,fuerte in F[orden[(bar//2)%8]]:
                cc=triad(prog[(bar+s//16)%len(prog)],scale); m=sm[i]
                if fuerte: m=min((x+o for x in cc for o in(0,12,24)),key=lambda y:abs(y-m))
                n=int(l*S*SR*.95); add(ld,lead(m,n),t0+s*S,.32 if hard else .14 if style=="industrial" else .2)
    def st(x,d,w):
        A,C=x.copy(),x.copy(); k=int(d*SR)
        for i in range(1,5):
            e=np.zeros_like(x); e[k*i:]=x[:-k*i]*(.42**i)*w; (A if i%2 else C)[:]+=e
        return np.stack([A,C])
    n=int(1.2*SR); ir=np.stack([filt(noise(n),[300,7000],"band",2)*np.exp(-np.arange(n)/SR*5) for _ in(0,1)]); ir/=np.sqrt((ir**2).sum(1,keepdims=True)); rev=lambda x:np.stack([fftconvolve(x,ir[i])[:len(x)] for i in(0,1)])
    mus=st(ar,3*S,.3 if hard else .8)*.9+st(ld,3*S,.25 if hard else .7)+.25*rev(ld+ar*.6)+np.stack([pd,np.roll(pd,350)])
    mix=mus*duck*(1.25 if hard else 2.3)+ba*duck*np.sqrt(duck)*.5+dr*(.62 if hard else .72)
    mix[:,:SR*2]+=mix[:,N:]; mix=mix[:,:N]; mix=np.stack([filt(m,30,"high",2) for m in mix]); mix/=np.percentile(np.abs(mix),99.5); mix=np.tanh(mix*1.05)*.89
    w=f"/tmp/{name}.wav"; wavfile.write(w,SR,(mix.T*32767).astype(np.int16)); subprocess.run(["ffmpeg","-v","error","-y","-i",w,"-c:a","libvorbis","-q:a","5",f"out/{name}.ogg"],check=True); os.remove(w)
    db=lambda x:round(20*np.log10(np.sqrt((x[:N]**2).mean())+1e-9),1); print(name,style,bpm,round(N/SR,1),"dr",db(dr),"ba",db(ba),"ar",db(ar),"ld",db(ld),"pd",db(pd),flush=True)
Z="MusicZone"; J="MusicBoss"
T={Z+"Level1":("darksynth",140,40,"menor",[40,40,36,38,40,40,43,35],"galope",11),
Z+"TheGrid":("darksynth",146,38,"menor",[38,38,41,36,38,38,34,36],"octavas",22),
Z+"PlasmaFrontier":("breaks",150,41,"menor",[41,41,37,39,41,41,44,39],"sincopa",33),
Z+"DroneHive":("industrial",142,36,"frigio",[36,36,37,36,36,36,44,43],"motor",44),
Z+"CorruptedSignalZone":("breaks",160,39,"frigio",[39,39,40,39,39,37,35,40],"sincopa",55),
Z+"CoreChamber":("industrial",152,42,"armonica",[42,42,38,37,42,42,47,37],"rodante",66),
Z+"Sector7":("darksynth",158,43,"armonica",[43,43,39,38,43,43,36,38],"motor",77),
"MusicCrescendoA":("darksynth",166,40,"armonica",[40,36,38,35,40,36,45,35],"rodante",88),
"MusicCrescendoB":("industrial",168,38,"armonica",[38,34,36,33,38,34,43,33],"motor",99),
J+"Sentinel":("hardcore",176,40,"menor",[40,40,36,38,40,40,43,38],None,101),
J+"DataCrawler":("hardcore",182,38,"frigio",[38,38,39,38,38,36,34,39],None,102),
J+"Bulwark":("hardcore",170,36,"menor",[36,36,39,34,36,36,44,43],None,103),
J+"Hivemind":("hardcore",188,41,"frigio",[41,41,42,41,41,39,37,42],None,104),
J+"Specter":("hardcore",194,39,"armonica",[39,39,35,34,39,39,44,34],None,105),
J+"NexusCore":("hardcore",200,40,"armonica",[40,40,36,35,40,45,43-3,35],None,106)}
for n in sys.argv[1:] or T: make(n,*T[n],bars=64 if T[n][0]=="hardcore" else 56 if "Zone" in n else 48)
