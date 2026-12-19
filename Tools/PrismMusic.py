"""Refraction • PRISM SEA. Original 32-bar loop in E minor for SKY GUN RACE.
Render with CourseMusic.py --track Refraction --source <originals>.
All instrument voices are produced here. The room and delay wrap with the score.
"""
import numpy as np
import soundfile as sf
from scipy import signal

SR = 48000
TEMPO = 180
SEED = 982327
BEAT = 60 * SR // TEMPO
N = 32 * 4 * BEAT
TAU = np.pi * 2
# Four luminous chords over a moving bass. Voice leading keeps upper notes close.
CHORDS = {
    "C": (36, [55,60,64,67,72]), "D": (38, [54,57,62,66,69]),
    "E": (40, [55,59,64,67,71]), "G": (31, [55,59,62,67,71]),
    "A": (33, [57,60,64,69,72]), "B": (35, [54,59,63,66,71]),
    "F": (42, [54,57,62,66,69]), "b": (35, [55,59,62,67,71]),
}
CHANGES = "CDEG" "CADB" "ECDG" "CDAB" "CEbD" "ACDB" "CDGE" "CADB"
# Each token gives the note name and its sixteenth-note length. Dots are rests.
PITCH = {"e":76,"f":78,"g":79,"a":81,"b":83,"c":84,"d":86,"E":88,
         "F":90,"G":91,"A":93,"B":95,"D":87,"l":71,"m":72,"n":74}
THEME = [
 "b3 g1 e2 g2 c3 b1 g2 e2","a3 f1 n2 f2 a2 b2 d3 a1",
 "b4 E3 b1 g2 a2 b2 g2","d3 b1 g2 f2 n4 .2 g1 a1",
 "b3 g1 e2 g2 c3 b1 g2 e2","a3 c1 E2 c2 b3 a1 e2 g2",
 "f2 a2 d3 a1 F3 E1 d2 a2","b6 .2 f2 g2 a2 D2",
 "E3 b1 g2 b2 E2 F2 G2 E2","c4 g2 e2 g3 b1 c2 b2",
 "a2 d2 F3 d1 a2 b2 d2 a2","b3 d1 G2 F2 d3 b1 g2 a2",
 "c3 E1 G2 E2 c2 b2 g2 e2","a2 d2 F3 E1 d2 a2 f2 n2",
 "e2 a2 c2 E2 A3 G1 E2 c2","b4 D2 F2 b4 .4",
 "E6 .2 g2 c2 b2 g2","b6 .2 e2 g2 b4",
 "G6 .2 d2 b2 g4","a4 f4 d4 .4",
 "e2 a2 c2 b2 a3 e1 g2 a2","g2 c2 E2 c2 b3 g1 e2 g2",
 "a2 d2 F2 d2 a2 f2 d2 F2","D4 b2 a2 f2 a2 b2 D2",
 "E3 c1 g2 c2 E2 F2 G2 E2","F3 d1 a2 d2 F2 G2 A2 F2",
 "G3 d1 b2 d2 G3 F1 d2 b2","E4 b3 g1 e4 .2 g1 a1",
 "b3 g1 e2 g2 c3 E1 G2 E2","A4 G2 E2 c3 b1 a2 e2",
 "a2 b2 d2 F2 A3 F1 d2 a2","b4 D3 F1 b2 a2 f2 D2",
]

def timeline(seconds):
    return np.arange(round(seconds*SR),dtype='f') / SR

def hz(note):
    return 440.*2**((note-69)/12.)

def filter_audio(x, cut, kind="lowpass", order=2):
    return signal.sosfilt(signal.butter(order,cut,btype=kind,fs=SR,output="sos"),x).astype("f")

def curve(t, points):
    return np.interp(t,*zip(*points)).astype("f")

def add(bus, pos, x, level, pan=0.):
    # pos is in quarter notes. Wrapping also preserves releases across bar 32.
    start=round(pos*BEAT)%N
    m=min(len(x),N-start)
    for ch,v in enumerate((1-pan,1+pan)):
        gain=level*np.sqrt(v*.5)
        bus[ch,start:start+m] += x[:m]*gain
        if m<len(x):bus[ch,:len(x)-m] += x[m:]*gain

def glass(note, tiny=False):
    # Short inharmonic attack over a warmer, slowly beating glass fundamental.
    t=timeline(.56 if tiny else 1.64)
    f=hz(note)
    x=np.zeros_like(t)
    length=(.14 if tiny else .385)*(660/f)**.21
    for r,a,decay in [(1,.69,1),(1.0026,.31,.82),(2.003,.26,.68),
                      (2.706,.136,.32),(3.992,.107,.24),(5.41,.066,.135),(7.06,.037,.071)]:
        if f*r<13900:
            x+=a*np.sin(TAU*f*r*t+.2*np.sin(26*t))*np.exp(-t/(length*decay))
    return x*(1-np.exp(-t*800))*np.minimum(1,(t[-1]-t)*15)*(660/f)**.26

def shimmer(note, seconds, spread, slow=False):
    t=timeline(seconds+.18)
    f=hz(note)
    wave=np.zeros_like(t)
    # Detuned string-like harmonics with a short bright opening on the offbeat.
    for cents in (-11,-3,5,12):
        phase=t*TAU*f*2**((cents+spread)/1200)+.07*np.sin(t*14+cents)
        for h in range(1,7 if slow else 10):
            amp=(.83**(h-1)/h**.59)
            wave+=amp*np.sin(h*phase+.4*h*h+cents*.12)*np.exp(-t*(h-1)*(.3 if slow else 4.5))
    attack=.18 if slow else .009
    return (wave*.29*(1-np.exp(-t/attack))*np.exp(-np.maximum(0,t-seconds)*26)
            *np.exp(-t*(.32 if slow else 3.75))*np.minimum(1,(t[-1]-t)*42))

def bass(note,beats):
    t=timeline(beats/3+.022)
    p=TAU*hz(note)*(t+.00095*(1-np.exp(-t*180)))
    upper=np.sin(2*p+.53*np.sin(2*p))+.36*np.sin(3*p)+.22*np.sin(5.01*p)+.09*np.sin(8*p)
    x=.76*np.sin(p)+.36*upper*np.exp(-t*4)
    return np.tanh(1.45*x)*(1-np.exp(-t*650))*np.clip((t[-1]-t)/.034,0,1)

def drums(rng):
    t=timeline(.34)
    p=TAU*(49*t+122*.027*(1-np.exp(-t/.027))+63*.004*(1-np.exp(-t/.004)))
    kick=np.tanh(1.84*np.sin(p))*np.exp(-t*8.4)
    kick+=.21*filter_audio(rng.normal(size=len(t)),2800,'highpass')*np.exp(-t*650)
    kick*=curve(t,[(0,0),(.0006,1),(.22,1),(.29,0)])
    t=timeline(.33)
    skin=np.sin(TAU*(195*t+3.4*(1-np.exp(-t*47))))+.25*np.sin(t*TAU*358)
    noise=filter_audio(rng.normal(size=len(t)),[980,11700],"bandpass")
    slap=sum(np.exp(-np.maximum(0,t-d)*158)*(t>d) for d in (.002,.009,.017,.025))
    snare=np.tanh(.92*skin*np.exp(-t*24)+noise*(.30*slap+.54*np.exp(-t*14)))
    return kick,snare

def render(path):
    assert len(CHANGES)==len(THEME)==32
    rng=np.random.default_rng(SEED)
    beat,low,mids,lead,chimes=(np.zeros((2,N),'f') for i in range(5))
    kick,snare=drums(rng)
    hats=[]
    for decay in (65,43,15,2.7):
        t=timeline(min(2.1,6/decay))
        x=filter_audio(rng.normal(size=len(t)),[6700,14200],"bandpass")
        x+=.12*sum(np.sin(TAU*f*t) for f in [5443,7971,8383,9640,10525])
        hats.append(x*np.exp(-decay*t)*(1-np.exp(-1500*t)))
    cache={}
    def ring(bus,note,t,vol,pan=0,small=False):
        if (note,small) not in cache:cache[note,small]=glass(note,small)
        add(bus,t,cache[note,small],vol,pan)
    for bar,(chord,melody) in enumerate(zip(CHANGES,THEME)):
        r,voicing=CHORDS[chord]
        start=4*bar
        open_space=16<=bar<20
        build=20<=bar<=23
        driving=8<=bar<16 or bar>=24
        turn=bar in [7,15,23,31]
        for side in [-1,1]:
            for k,note in enumerate(voicing[:4]):
                add(mids,start-.07,shimmer(note,1.36,side*4+k,True),.089 if open_space else .069,side*.72)
        # Bell theme and octave answer.
        at=0
        for token in melody.split():
            letter=token[0]
            ticks=int(token[1:])
            pos=start+at/4
            if letter!='.':
                note=PITCH[letter]
                accent=1 if at%4==0 else .88 if at%2==0 else .78
                ring(lead,note,pos,.345*accent,-.12 if at<8 else .12)
                if ticks>=3 or (at==0 and bar%2==0):
                    ring(chimes,note+12,pos+.012,.148,.54 if bar%2==0 else -.54)
                if driving or build or (bar<8 and ticks>=2):
                    add(mids,pos,shimmer(note-12,ticks/12,-1),(.172 if driving else .108)*accent,.06)
            at+=ticks
        assert at==16,(bar,at)
        # Oscillating broken chords, with ascending flurries at the end of a phrase.
        arp=[0,2,3,4,2,3,1,2] if bar%2==0 else [4,3,2,1,3,2,0,1]
        for j in range(16):
            if open_space and j%2:continue
            tone=voicing[arp[j%8]]+12+(12 if j%8==3 else 0)
            ring(chimes,tone,start+j*.25,.113*(1 if j%2 else .68),
                 .77*np.sin(j*1.078+bar),True)
        if bar%4==0 or bar in (18,22,30):
            # High glints in a widening fan, then a much softer mirrored answer.
            for j,k in enumerate([0,1,2,4,3,2,4,3]):
                ring(chimes,voicing[k]+(24 if j>=2 else 12),start+.0625+j*.125,
                     .21-.009*j,.82-j*.21,True)
                ring(chimes,voicing[k]+24,start+1.625-j*.0625,
                     .093,j*.19-.64,True)
        if bar%4==3 or open_space:
            for j,k in enumerate([0,1,2,3,4,2,3,4]):
                ring(chimes,voicing[k]+(12 if j<5 else 24),start+3+j*.125,
                     .09+j*.009,-.86+j*.236,True)
        for q in range(4):
            t=start+q
            if not open_space:
                if not (turn and q==3):
                    add(beat,t,kick,1.025)
                # Accelerating octave bass between the kicks.
                for offset,octave,gain in [(.25,0,.27),(.50,0,.49),(.75,12 if q%2==0 else 0,.35)]:
                    if turn and q==3 and offset>.5:continue
                    add(low,t+offset,bass(r+octave,.23),gain)
                if not (turn and q==3):
                    for k,note in enumerate(voicing[:3]):
                        add(mids,t+.5,shimmer(note,.125,k-1),.089,(-.63,.14,.63)[k])
            else:
                if q in (0,3):add(beat,t,kick,.79)
                if q%2==0:add(low,t,bass(r,1.63),.36)
            if (not open_space and q%2==1) or (open_space and q==2):
                add(beat,t+.006,snare,.42 if open_space else .58)
            for i in range(4):
                if i%2 and (open_space or bar<4):continue
                hat=2 if i==2 and not open_space else (q+i+bar)%2
                add(beat,t+i*.25,hats[hat],(.077 if i==2 else .048 if i%2==0 else .03)*rng.uniform(.8,1.16),.42 if i%2 else -.35)
            if q in (0,2) and not open_space:
                add(beat,t+.75,snare,.082,.3)
            if turn and q>=2:
                for i in range(1,4):
                    add(beat,t+i*.25,snare,.15+.079*(i+q-2),.27*(i-2))
        if bar%8==0:
            add(beat,start,hats[3],.139,.31)
        if turn:
            rev=hats[3][::-1].copy()
            add(beat,start+4-len(rev)/BEAT,rev,.136,-.35)
    # The delay bounces in dotted eighths. Long, diffuse returns make a second
    # layer of harmonics without feeding the kick or bass into the cavern.
    field=lead+chimes
    for tap,gain in enumerate([.33,.215,.121,.072],1):
        reflection=np.roll(field[::-1] if tap%2 else field,round(tap*.75*BEAT),axis=1)
        for k in range(2):
            lead[k]+=gain*filter_audio(reflection[k],5900)
    t=timeline(3.25)
    for k in range(2):
        ir=filter_audio(rng.normal(size=len(t)),[320,8800],'bandpass')*(1-np.exp(-t*24))*np.exp(-t*2.35)
        ir[:int(SR*.039)]=0
        ir/=np.linalg.norm(ir)
        for pos,amp in [(.053,.3),(.091,.19),(.135,.14),(.218,.105)]:
            ir[int((pos+rng.uniform(0,.01))*SR)]+=amp
        send=.71*field[k]+.29*field[1-k]+.29*mids[k]+.058*beat[k]
        wet=signal.oaconvolve(send,ir.astype('f'))
        wet[:len(wet)-N]+=wet[N:]
        lead[k]+=.46*wet[:N]
    x=timeline(1/3)
    duck=curve(x,[(0,.54),(.058,.55),(.15,1),(.319,1),(1/3,.54)])
    for k in range(2):
        backing=mids[k]+low[k]
        backing.reshape(-1,BEAT)[:]*=duck
        lead[k]=lead[k]+1.18*chimes[k]+beat[k]+backing
        lead[k]=np.tanh(1.01*lead[k])
    # One bar of preroll and postroll for the common course mastering tool.
    wave=lead.T
    sf.write(path,np.concatenate([wave[-4*BEAT:],wave,wave[:4*BEAT]]),SR,subtype="PCM_24")
