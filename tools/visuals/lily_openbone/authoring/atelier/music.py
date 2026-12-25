"""The flower train. A small stereo instrument rack and the score of Eleven.

All sounds here are generated locally. The actor's supplied 48 kHz firing
recording remains on the animation event, outside the music stem.
"""
from repertoire import *
import math,numpy as np,soundfile as sf
from scipy.signal import butter,sosfilt,fftconvolve
from math import tau,pi
OUT=MOD/'lily/audio/encore'
R=48000
def note(i):return 440*2**((i-69)/12)
def sec(t):return int(round(t*R))
def axis(t):return np.arange(sec(t))/R
def sigmoid(z):return .5-.5*np.cos(pi*np.clip(z,0,1))
class Session:
    def __init__(self,length,seed=7):
        self.bus=np.zeros((sec(length),2))
        self.rng=np.random.default_rng(seed)
    def add(self,at,x,gain,pan=0):
        n=sec(at);w=min(len(x),len(self.bus)-n)
        if w<2:return
        x=x[:w,None]if x.ndim==1 else x[:w]
        assert -1<=pan<=1 and np.isfinite(gain), (at,pan,gain)
        self.bus[n:n+w]+=x*gain*np.sqrt(np.array([1-pan,1+pan]))*.707
    def tone(self,at,d,f,g=.2,pan=0,rate=4,atk=.002,end=None,vibrato=0,phase=0):
        t=axis(d);end=end if end is not None else f
        freq=f+(end-f)*t/d
        x=np.sin(tau*np.cumsum(freq*(1+vibrato*np.sin(34*t)))/R+phase)
        self.add(at,x*np.exp(-rate*t/d)*sigmoid(t/atk)*sigmoid((d-t)/min(.082,d*.3)),g,pan)
    def air(self,at,d,low,high,g=.24,pan=0,atk=.002,rate=4):
        t=axis(d);x=self.rng.normal(size=len(t))
        x=sosfilt(butter(3,[low,high],btype='bandpass',fs=R,output='sos'),x)
        x/=max(.0005,np.std(x))
        self.add(at,x*sigmoid(t/atk)*np.exp(-rate*t/d)*sigmoid((d-t)/min(.131,d*.35)),g,pan)
    def bell(self,at,p,g,pan=0,d=1.8,metal=1):
        for i,(a,b,w) in enumerate([(1,1,3.4),(2.002,.41,4.6),(2.71,.21*metal,6.7),(3.99,.22,9),(5.36,.16*metal,7.5),(6.93,.12,7),(9.25,.069*metal,13)]):
            if a*note(p)<19000:self.tone(at,d,note(p)*a,b*g,pan,w,.0011,vibrato=.00092*i)
        self.air(at,.04,900,7200,.08*g,pan)
    def piano(self,at,p,g,d=2.6,pan=0):
        f=note(p)
        for i in range(1,10):
            q=f*i*(1+.000079*i*i)
            for s in (-1,1):
                self.tone(at,d,q*(1+s*.00104),g*(.55/i**1.29),pan+.097*s,3.8+i*.72,.0037,phase=.3*i)
        self.air(at,.144,90,1800,.063*g,pan)
        self.tone(at,.211,164,.091*g,pan,5,.0018,58)
    def bow(self,at,p,g,d,pan=0):
        for j in range(1,9):
            self.tone(at,d,note(p)*j,g/j**1.66,pan,.73,min(.53,d*.36),vibrato=.0034,phase=j*.17)
        self.air(at,d,490,3700,g*.043,pan,.38,.66)
    def clack(self,at,g,pan=0):
        self.tone(at,.156,283,g,pan,7,.00036,82)
        self.tone(at,.31,97,g*.47,pan,6,.00065,41)
        self.air(at,.071,150,1049,.53*g,pan,.00031)
        self.air(at,.047,2000,9381,.21*g,pan,.00042)
    def boom(self,at,g,pan=0):
        self.tone(at,.59,116,g,pan,3.9,.0023,19)
        self.tone(at,.34,197,g*.55,pan,6,.0016,41)
        self.air(at,.19,88,4800,g*.65,pan)
        self.air(at,1.22,34,377,g*.62,pan,.014)
        for i in range(11):self.air(at+.011+i*.023,.107,277+i*91,2563,.13*g*(1-i*.07),math.sin(4*i)*.59,.0012)
    def paper(self,at,g):
        for j in range(5):self.air(at+.039*j,.061+.014*j,781,6572,g*.74,-.29+.17*j,.009)
    def birds(self,at,g,pan):
        for j in range(4):
            self.tone(at+j*.096,.083,2368+j*327,g,pan,1.8,.016,4384-j*315,vibrato=.041)
        self.tone(at+.477,.32,2846,g*.76,pan,1.2,.034,1614,vibrato=.026)
    def write(self,name,level=.73,wet=.12,tail=.36,fade=.13):
        x=self.bus
        if wet:
            t=axis(tail)
            for i in range(2):
                z=self.rng.normal(size=len(t))*np.exp(-t*5/tail)*sigmoid((t-.019)/.053)
                z=sosfilt(butter(2,[190,5061],btype='bandpass',fs=R,output='sos'),z)
                z/=max(.001,np.linalg.norm(z))
                x[:,i]+=wet*fftconvolve(x[:,i],z)[:len(x)]
        x=np.tanh(x)
        x*=level/max(.001,np.max(abs(x)))
        x[-sec(fade):]*=sigmoid(axis(fade)[::-1]/fade)[:,None]
        # libsndfile's Windows Vorbis writer uses temporary stack storage
        # proportional to the submitted block. Feed the long score in chunks.
        with sf.SoundFile(OUT/(name+'.ogg'), 'w', R, 2, subtype='VORBIS') as out:
            for i in range(0,len(x),8192):out.write(x[i:i+8192])
def effect(shot,i):
    k=shot.sound
    if k=='shot':return
    d=1.52
    m=Session(d,35+i)
    base=[57,62,64,66,69,71,74][i%7]
    s=(-1)**i
    if k in ('bell','chime','wish','bloom','festival','lull','piano','toll'):
        if k=='toll':
            m.bell(0,41+i%4,.37,0,1.8);m.bow(.11,50,.149,1.169,-.31);m.air(.01,.71,144,1200,.03)
        elif k=='piano':
            for j,a in enumerate([0,7,12,14]):m.piano(.091*j,base-12+a,.32-.032*j,1.4,-.34+.19*j)
        elif k=='lull':
            for j,a in enumerate([12,7,4,0]):m.bell(.121*j,base+a,.14-.02*j,.34-.18*j,1.46,.18)
            m.bow(0,base-12,.15,1.115)
        elif k=='festival':
            for j in range(4):
                m.air(.122*j,.309,91,2716,.123-.015*j,math.sin(j*4)*.49)
                m.bell(.119*j,base+[0,7,16,19][j],.19-.025*j,-.42+j*.261,1.1)
        else:
            if shot.draw=='BellStaff':
                for j,a in enumerate([0,7,14]):m.bell(.102*j,base-7+a,.21,.51*(j-1),1.3)
            else:
                for j,a in enumerate({'chime':[0,7,12,16],'wish':[7,12,19,24],'bloom':[0,5,12,17],'bell':[0,12,7]}[k]):
                    m.bell(.066*j,base+a,.24/(1+j*.48),-.25+j*.16,1.321)
            m.air(0,.673,820,5481,.032,0,.073,2)
    elif k in ('glass','pour','perfume','breath','wind','hush','curtain'):
        m.air(0,.55,221,5207,.075,-s*.43,.034,2.9)
        m.air(.072,.789,396,3690,.07,s*.48,.159,3)
        if k in ('glass','pour'):
            m.bell(0,base+12,.27,0,.62,1.2)
            for j in range(3 if k=='glass' else 11):
                f=m.rng.uniform(406,1131)
                m.tone(0.078+.043*j,.092,f,.176,math.sin(j*7)*.51,4,.003,f*2)
        elif k=='hush':
            m.clack(0,.31);m.tone(.046,.191,211,.19,0,4,.006,33)
        elif k=='curtain':
            m.boom(0,.431);m.bell(0,base,.29);m.paper(.13,.097)
        elif k=='wind':m.birds(.227,.041,.37)
        else:
            m.bow(0,base,.16,1.082)
            for j in range(4):m.bell(.063*j,base+[0,7,12,16][j],.082,math.sin(3*j)*.44,.79,.48)
    elif k=='train':
        for j in range(3):
            m.clack(.19*j,.38-.068*j,-.41+.42*j);m.clack(.061+.19*j,.23-.042*j,-.38+.41*j)
        for j in [0,7,10]:m.tone(.034,.929,note(base-8+j),.09,0,1.8,.089,note(base-10+j),.003)
        m.air(.058,1.07,122,4523,.065,.21,.147,2.61)
    elif k=='phone':
        for j in range(2):
            for f in (442,481):m.tone(.184*j,.139,f,.16,0,.31,.006)
        m.air(.298,.234,289,3924,.16);m.clack(.332,.49)
    elif k in ('heart','heartbeat'):
        for j in range(2):
            m.tone(j*.15,.32,109,.38-j*.08,0,6,.006,31)
            m.air(j*.15,.218,62,231,.155,0,.009)
        m.bell(.078,base,.098,0,1.29,.22)
    elif k=='mew':
        for j in range(1,6):
            f=(373+i%4*29)*j
            m.tone(0,.143,f,.19/j,0,.29,.011,f*1.57,.012)
            m.tone(.13,.38,f*1.57,.19/j,0,3,.019,f*.72,.019)
        m.bell(.23,base+11,.137,.18,.72)
    elif k=='seal':
        m.clack(0,1.1);m.clack(.031,.35)
        m.paper(.069,.064);m.bell(.02,base-14,.14,0,.826)
    elif k=='ignition':
        m.air(0,.36,114,4927,.39,0,.004,3)
        m.tone(0,.231,196,.64,0,4,.002,37)
        m.tone(.017,.2,561,.128,.24,1.5,.017,1093)
    elif k=='shatter':
        m.boom(0,.41)
        for j in range(19):m.bell(.015*j,71+int(m.rng.uniform(1,32)),.08,(m.rng.random()-.5)*1.42,.48)
    elif k in ('pulse','ward','banner','gate'):
        m.clack(0,.59);m.tone(0,.44,78,.31,0,3,.002,39)
        m.air(.013,.47,271,6731,.104,0,.037)
        for j in [0,7,12]:m.bell(0,base-7+j,.177,0,1.09)
        if k=='banner':m.paper(.071,.048)
    else:raise KeyError(k)
    m.write(shot.key,level=.59 if k not in ('seal','shatter','ignition') else .8,wet=.11 if k=='seal' else .207)
def short():
    OUT.mkdir(exist_ok=True,parents=True)
    for i,q in enumerate(SHOTS.values()):effect(q,i)
    for i,name in enumerate(['contact','chord','blast','shard','paw','block']):
        m=Session(1.26,170+i)
        if name=='blast':m.boom(0,.92)
        elif name=='chord':m.clack(0,.51);m.bell(.004,65,.191,0,.71)
        elif name=='shard':m.clack(0,.49);m.air(0,.19,462,7813,.23);m.bell(.011,88,.22,0,.334)
        elif name=='paw':m.clack(0,.379);m.tone(.01,.15,396,.26,0,3,.004,850)
        elif name=='block':m.clack(0,.526);m.bell(0,45,.29,0,.56)
        else:m.clack(0,.83);m.air(0,.251,114,1164,.32)
        m.write(name,.87 if i==2 else .58,.13)


def eleven():
    """The last train, 15.80 s. Bell pitches D/A/E are the melodic cell.
    The silhouette breaks at 6.20, when Spine supplies the original attack.
    The last 5.2 s of the natural release can sustain under the score page.
    """
    OUT.mkdir(exist_ok=True,parents=True)
    m=Session(21,1111918)
    # On the empty platform a piano begins a phrase it cannot finish.
    m.air(0,5.85,65,511,.082,-.12,.54,1.47)
    m.air(.25,3.76,447,2270,.022,.36,.91,.5)
    for i,(at,p,g) in enumerate([(.13,50,.26),(.36,69,.30),(.93,62,.2),(1.54,64,.172),(2.29,57,.231),(2.53,60,.163)]):
        m.piano(at,p,g,2.8,-.29+.1*i)
    # The weapon clears the holster, then the second palm closes over the grip.
    m.clack(2.287,.093,-.38)
    m.air(2.31,.419,882,3300,.042,-.38,.11)
    m.clack(3.454,.078,-.27)
    for j in range(3):
        m.bow(.05+.44*j, [38,45,53][j],.117,3.67,-.51+.4*j)
        m.bow(2.53+.18*j,[34,41,52][j],.151,2.73,-.39+.36*j)
    # No pendulum or stamp. Hold a breath before ignition.
    m.air(4.603,1.171,204,1481,.113,-.36,.837,.91)
    for k in range(6):
        m.tone(4.811+.064*k,.944-.046*k,94*2**(k*.25),.098,-.48+.182*k,1.41,.449,196*2**(k*.27))
    # No duplicated firing transient. A distant echo and fragments arrive later.
    m.boom(6.237,.67,.59)
    m.boom(6.41,.228,-.49)
    for i in range(23):
        s=m.rng.uniform(-.89,.94)
        m.bell(6.307+i*.037, int(m.rng.integers(69,94)),.066*(1-i/30),s,.471,.7)
        m.air(6.461+i*.091,.26,399+i*40,4558,.052*(1-i/30),s,.028)
    m.air(6.316,2.74,90,394,.172,.37,.18,3.7)
    m.bell(7.217,57,.132,-.31,2.084,.21)
    m.tone(6.351,2.771,841,.047,.039,2.93,.399,838)
    # The second half completes the phrase, moving from minor into D major.
    for at,p in [(9.158,50),(9.67,57),(10.17,64),(10.67,66),(11.164,62),(11.439,69),
                 (12.16,71),(12.666,69),(13.157,66),(13.663,64),(14.172,62),(14.666,57),
                 (15.147,62),(15.641,69),(16.15,74),(16.411,76),(17.158,73),(17.665,69),
                 (18.154,74),(18.674,81),(19.155,86)]:
        m.piano(at,p,.21 if p<74 else .17,2.84,-.24+.08*(p%7))
    for i,chord in enumerate([(38,45,52,57),(43,50,59,62),(47,54,62,66),(45,52,59,64),(38,45,54,62)]):
        for j,p in enumerate(chord):
            m.bow(9.033+i*2+.044*j,p,.087 if j>0 else .118,2.72,-.58+.38*j)
            m.piano(9.158+i*2+.063*j,p,.119,3,-.38+.23*j)
        if i>0:m.bell(9.159+i*2,chord[3]+12,.089,.37,2.821,.19)
    # Charge. Two harmonic strands converge, then one straight blue-white
    # release. The original lily_fire transient is fired by the actor.
    for j,sign in enumerate([-1,1]):
        m.tone(3.673,2.48,162+sign*49,.087,sign*.67,-.26,.966,782,.001)
        m.tone(4.205,1.913,371+sign*52,.044,sign*.39,-.51,.639,1564,.001)
        m.air(4.583,1.566,391,4438,.044,sign*.27,1.234,.37)
        m.tone(6.202,.554,1515+sign*28,.151,sign*.42,2.53,.002,176,.009)
        m.tone(6.208,.899,194+sign*16,.327,sign*.56,3.7,.002,30)
    m.air(6.204,.673,233,6531,.268,.15,.004,3.9)
    m.air(6.278,.883,70,994,.219,.31,.108,4)
    # Armoured sections hit the threshold before lighter pieces settle.
    for j,d in enumerate([.686,.71,.784,.83,.858,.867,1.114]):
        at=6.20+d
        m.clack(at,.26 if j in [2,5] else .117,.286+.054*j)
        m.bell(at,51+3*j,.093 if j in [2,5] else .047,.156+.08*j,.537,1.32)
    # Cross-ties give way in arcs before the girders reach the ground.
    for i,at in enumerate((8.21,8.51,8.86,9.15,9.48,9.74,10.07,10.26)):
        pan=(-.71 if i%2==0 else .59)+.036*i
        m.air(at-.24,.73,96,892,.059,pan,.238,2.4)
        m.clack(at,.056+.021*(i%3),pan)
        m.tone(at,.62,131+i*24,.042,pan,3.0,.015,43+i*8)
        m.air(at+.025,.57,690,2682,.021,pan,.023,4.1)
    for i in range(15):
        m.air(10.292+i*.223,.216,312,1810,.038*math.sin(pi*(i+1)/16),-.74+i*.09,.058,2.4)
    m.birds(11.223,.027,-.65);m.birds(14.107,.021,.61);m.birds(18.772,.019,-.16)
    m.air(9.96,10.84,170,1443,.022,-.32,1.6,.48)
    m.write('eleven',.87,.198,1.27,.91)

if __name__=='__main__':
    import sys
    if 'eleven' not in sys.argv:short()
    if 'short' not in sys.argv:eleven()
