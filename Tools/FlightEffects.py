"""SKY GUN RACE effects. Run python Tools/FlightEffects.py at the project root.
Original DSP and dry CC0 layers. See AudioSources/README.md for sources.
"""
from pathlib import Path
import wave

import numpy as np

RATE = 48000
OUT = Path("Assets/Resources/RaceAudio")
TAU = 2 * np.pi


def clock(seconds):
    return np.arange(round(RATE * seconds)) / RATE


def band(t, seed, low, high):
    """A different noise field for every layer, with soft spectral edges."""
    bins = np.fft.rfftfreq(t.size, 1 / RATE)
    wind = np.fft.rfft(np.random.default_rng(seed).standard_normal(t.shape))
    curve = np.exp(-(bins / high)**4) * (1 - np.exp(-(bins / low)**4))
    x = np.fft.irfft(wind * curve, n=len(t))
    return x / x.std()


def later(x, seconds):
    n = round(RATE * seconds)
    return np.pad(x, (n, 0))[:len(x)]


def env(t, attack, release):
    return (1 - np.exp(-t / attack)) * np.exp(-t / release)


def write_gate(name, x, level):
    # Remove subsonics and tame high fizz before the file goes through Unity.
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    filt = np.exp(-(f / 11700)**6) * (1 - np.exp(-(f / 42)**4))
    x = np.fft.irfft(np.fft.rfft(x) * filt, n=len(x))
    x = np.tanh(x) * level
    x[:16] *= np.linspace(0, 1, 16)
    x[-800:] *= np.linspace(1, 0, 800)**2
    with wave.open(str(OUT / (name + ".wav")), "wb") as dst:
        dst.setparams((1, 2, RATE, 0, "NONE", "NONE"))
        dst.writeframes(np.round(32767 * x).astype("<i2").tobytes())
    print(name, len(x), "peak %.2f   RMS %.1f dB" %
          (np.max(np.abs(x)), 10 * np.log10(np.mean(x*x))))


SOURCES = Path(__file__).with_name("AudioSources")


def sample(t, name, rate=1.0, offset=0.0):
    with wave.open(str(SOURCES / (name + ".wav")), "rb") as f:
        assert f.getnchannels() == 1 and f.getframerate() == RATE
        x = np.frombuffer(f.readframes(f.getnframes()), "<i2").astype(float)
    x /= np.max(np.abs(x))
    start = max(0, np.argmax(np.abs(x) > .035)-24)
    return np.interp(start + (offset + t * rate) * RATE, np.arange(len(x)), x, left=0, right=0)


def room(x, seed, duration, low=260):
    # A short, irregular field of reflections, darkening towards the release.
    t = clock(duration)
    impulse = band(t, seed, low, 3900) * env(t, .007, duration*.24)
    impulse /= np.linalg.norm(impulse)
    size = len(t)+len(x)
    blurred = np.fft.irfft(np.fft.rfft(x, size)*np.fft.rfft(impulse, size), size)
    return blurred[:len(x)]


# The approved ring is kept sample-for-sample, including the original limiter.
def ring():
    """Pressure front, expansion, then the wake of a jet. No pitched motor layer."""
    t = clock(.963)
    k = 2210
    # The gate answers with an upward harmonic sweep before the engine kicks.
    tone = np.zeros_like(t)
    for i, f in enumerate([523.25, 784, 1046.5, 1568]):
        phase = TAU*f*(t-.0019*(1-np.exp(-t/.016)))
        bell = np.sin(phase) + .27*np.sin(phase*2.008)
        tone += later(.43*bell*env(t,.002,.108+.017*i),.042*i)
    tone += .36*later(tone,.167)
    # Broadband front with a close double impulse rather than a repeating pitch.
    pulse = TAU*(66*t + 1.85*(1-np.exp(-t/.011)))
    pressure = (np.sin(pulse)+.53*np.sin(2.07*pulse))*env(t,.0014,.058)
    front = band(t,k,1360,7200)*env(t,.001,.022)
    body = band(t,k+1,72,335)*env(t,.012,.193)
    air = band(t,k+2,315,2050)*env(t,.03,.194)
    spray = band(t,k+3,1700,7900)*env(t,.081,.235)
    sweep = np.exp(-((t-.091)/.085)**2)
    diffuse = 1+.133*band(t,k+5,4,24)
    blast = (.78*body+(.81+.29*sweep)*air+.38*spray)*diffuse
    blast += .69*pressure+.55*front+.27*later(front,.019)
    blast += .36*band(t,k+4,80,720)*env(t,.19,.32)
    blast *= 1-np.clip((t-.47)/.28,0,1)
    dry = later(blast*.84,.061)+tone
    write_gate("Gate",dry+.21*later(dry,.043),.84)


def master(x, peak, drive, loop=False):
    """Smooth band limits, preserve the leading edge, then control additive peaks."""
    f = np.fft.rfftfreq(len(x), 1/RATE)
    filt = np.exp(-(f/13400)**8) * (1 - np.exp(-(f/43)**4))
    if not loop:
        x[:12] *= np.linspace(0, 1, 12)
        tail = min(len(x)//5, 1440)
        x[-tail:] *= np.linspace(1, 0, tail)**2
    x = np.fft.irfft(np.fft.rfft(x) * filt, n=len(x))
    x = np.tanh(x * drive/np.max(np.abs(x)))
    if not loop:
        x[:10] *= np.linspace(0, 1, 10)
        x[-144:] *= np.linspace(1, 0, 144)
    x *= peak/np.max(np.abs(x))
    return x


def save(name, x, peak=.8, drive=1.55, loop=False):
    x = master(x,peak,drive,loop)
    pcm = np.round(32767*x).astype('<i2')
    with wave.open(str(OUT / (name+'.wav')), 'wb') as dst:
        dst.setparams((1, 2, RATE, 0, 'NONE', 'NONE'))
        dst.writeframes(pcm.tobytes())
    print('%-14s %4d ms   peak %.2f  RMS %5.1f dB' %
          (name, round(len(x)/48), peak, 10*np.log10(np.mean(x*x))))


def bend(t, start, end, speed):
    return TAU*(end*t + (start-end)*speed*(1-np.exp(-t/speed)))


def body(t, high, low, decay):
    p = bend(t, high, low, decay*.16)
    return (np.sin(p)+.52*np.sin(2*p)+.25*np.sin(3.04*p))*env(t,.00068,decay)


def tail(x, seed, size=.22, wet=.24):
    return x + wet*room(x,seed,size,194)


def click(t, seed, decay=.006):
    return band(t,seed,1750,10500)*env(t,.00021,decay)


def ping(t, hz, decay, bend_ratio=1.04):
    p = bend(t,hz*bend_ratio,hz,.008)
    return (np.sin(p)+.28*np.sin(2.01*p)+.09*np.sin(3.97*p))*env(t,.0007,decay)


def impacts():
    # Distinct short materials on the two sides of the hit marker.
    for i, (file, name, hz, rate) in enumerate([
            ("thud3","Contact",1515,1.43), ("clink2","Tag",2480,2.03)]):
        t = clock(.139 if i == 0 else .106)
        x = sample(t,file,rate)*np.exp(-t/.05)
        x += .21*click(t,360+i)+.35*body(t,760,257,.013)
        x += .23*ping(t,hz,.023,1.13)+.14*ping(t,hz*1.47,.032)
        if i == 0:
            x += .34*later(sample(t,"clink2",.85),.009)*np.exp(-t/.044)
        else:
            x += .16*later(ping(t,3310,.014),.011)
        save(name,tail(x,123+i,.079,.16),.74,2.25)

    # Destruction: the initial hit is played by the game. Leave room for it.
    t = clock(.635)
    x = 1.12*sample(t,"mechanical_explosion",2.24)*np.exp(-t/.198)
    x += .62*body(t,395,91,.071)+.31*band(t,417,110,1305)*env(t,.002,.069)
    x += .72*later(sample(t,"glass_breaking",1.67)*np.exp(-t/.26),.025)
    x += .18*later(ping(t,1238,.066),.043)+.14*later(ping(t,1860,.078),.088)
    save("Break",later(tail(x,418,.37,.30),.018),.86,2.5)

    t = clock(2.135)
    core = 1.21*sample(t,"mechanical_explosion",.87)
    core += .54*sample(t,"explosionCrunch_000",.98)*np.exp(-t/.26)
    core += .77*body(t,322,57,.129)+.37*band(t,700,120,1290)*env(t,.005,.163)
    boom = .89*sample(t,"lowFrequency_explosion_000",.78)
    boom += .51*band(t,701,58,225)*env(t,.096,.47)
    debris = sample(t,"glass_breaking",.88)+.52*sample(t,"rattle1",.72)
    wake = band(t,702,148,897)*env(t,.098,.385)
    x = core+later(boom,.036)+.34*later(debris,.18)+.35*wake
    x += .56*later(sample(t,"mechanical_explosion",1.41),.171)
    x += .15*later(sample(t,"clank1",1.83),.445)
    x += .41*room(core,705,1.3,72)
    save("Blast",later(x,.024),.87,2.43)

    t = clock(.337)
    strike = sample(t,"thud3",.76)+.37*sample(t,"impactPlate_heavy_002",.92)
    strike += .53*body(t,352,88,.054)+.22*click(t,771,.019)
    save("HullHit",tail(strike,774),.78,1.94)
    t = clock(.524)
    scrape = sample(t,"clank1",1.18)+.47*sample(t,"impactPlate_medium_001",.9)
    scrape += .54*body(t,260,74,.078)+.24*band(t,777,290,3250)*env(t,.017,.11)
    scrape += .35*later(sample(t,"rattle1",1.33),.079)
    save("Crash",tail(scrape,778),.75,2.2)

def shots():
    # Three short articulations keep 50 ms intervals legible, even on a phone.
    for i, hz in enumerate((143,156,137)):
        t = clock(.094)
        x = .80*body(t,544,hz,.015)
        x += .42*band(t,485+i,380,4700)*env(t,.00031,.008)
        x += .26*click(t,519+i,.003)+.49*sample(t,"thud3",2.2+i*.12)*np.exp(-t/.024)
        x += .63*later(sample(t,"mechanical1",2.5+i*.15),.009)*np.exp(-t/.034)
        x += .32*later(band(t,539+i,162,1740)*env(t,.001,.011),.008)
        save(["ShotRAPID","RapidB","RapidC"][i],tail(x,600+i,.073,.21),.71,1.74)

    # Salvo stagger versus a single receding jet.
    for salvo in (True, False):
        t = clock(.662 if salvo else .597)
        k = 931 if salvo else 941
        front = .69*body(t,370,89,.039)+.65*sample(t,"clank1",1.7)
        front += .31*band(t,k,463,6510)*env(t,.0004,.017)
        rush = .65*band(t,k+1,287,2270)*env(t,.038,.133)
        rush += .57*band(t,k+2,2530,8540)*env(t,.058,.148)
        rush += 1.55*sample(t,"thrusterFire_002",1.26,.52)*env(t,.014,.159)
        fly = np.sin(bend(t,1975 if salvo else 1799,430,.095)+.44*band(t,k+3,20,133))
        x = .72*front+later(.95*rush+.53*fly*env(t,.035,.138),.018)
        if salvo:
            x += 1.18*later(front,.086)+1.06*later(front,.177)+.36*later(rush,.159)
            x += .25*later(fly*env(t,.013,.096),.172)
        else:
            x += .61*later(rush,.092)+.38*later(body(t,305,64,.073),.024)
        save("ShotHEAVY" if salvo else "ShotPULSE",tail(x,k+6,.27),.78,2.18)

    # Rail: arc discharge, short crack and ionised tail.
    t = clock(.487)
    arc = np.sin(bend(t,4370,683,.031)+.68*np.sin(TAU*383*t))
    x = .4*arc*env(t,.00032,.047)+.48*body(t,721,104,.043)
    x += .35*click(t,488,.015)+.3*band(t,489,171,1140)*env(t,.002,.035)
    x += .47*later(sample(t,"mechanical_explosion",2.68)*np.exp(-t/.071),.009)
    x += .5*later(sample(t,"clink2",.77)*np.exp(-t/.137),.035)
    save("ShotFOCUS",tail(x,490,.46,.42),.79,1.93)

    t = clock(.302)
    # A fan of closely spaced transients and a mechanical catch.
    x = .83*body(t,436,124,.041)+.53*sample(t,"explosionCrunch_002",2.11)*np.exp(-t/.081)
    for i,at in enumerate((0,.006,.015,.027)):
        x += later(.29*click(t,61+i,.011)+.31*band(t,71+i,230,2160)*env(t,.0008,.019),at)
    x += .78*later(sample(t,"mechanical1",2.03),.060)*np.exp(-t/.186)
    save("ShotWIDE",tail(x,693,.22),.77,1.92)

    # Beam: all oscillators make integer cycles. The arc strike is played only once.
    t = clock(1.5)
    mod = np.sin(TAU*46*t)+.3*np.sin(TAU*54*t)
    core = np.sin(TAU*238*t+.57*mod)+.54*np.sin(TAU*476*t+.2*mod)
    corona = np.sin(TAU*950*t+1.55*mod+.58*np.sin(TAU*188*t))
    x = .135*core+.135*corona+.17*band(t,68,397,1850)+.093*band(t,69,2100,6010)
    x *= .90+.08*np.sin(TAU*38*t)+.06*np.sin(TAU*6*t)
    save("ShotECHO",x,.62,1.31,loop=True)
    t = clock(.142)
    x = .42*body(t,631,159,.03)+.22*click(t,888,.009)
    x += .33*np.sin(bend(t,230,770,.021))*env(t,.00053,.033)
    save("BeamStart",tail(x,889,.112),.68)

    t = clock(.619)
    x = .78*body(t,385,66,.092)+.23*click(t,664,.013)
    x += .46*sample(t,"thud3",.82)+.67*later(sample(t,"mechanical_explosion",1.49),.005)
    x += .41*later(band(t,667,140,1190)*env(t,.002,.063),.029)
    x += .61*later(sample(t,"clank1",1.55),.117)
    save("ShotFLUX",tail(x,665,.53,.32),.83,2.19)
    t = clock(.275)
    p = bend(t,1288,160,.021)
    x = (.38*np.sin(p+.61*np.sin(1.97*p))+.46*body(t,257,84,.04))*env(t,.0005,.039)
    x += .62*sample(t,"impactPlate_heavy_002",1.3)*np.exp(-t/.049)
    x += .33*band(t,441,340,3410)*env(t,.0003,.029)
    x += .39*later(body(t,416,89,.034),.021)
    save("ShotSURGE",tail(x,440,.18,.22),.8,1.82)

def warnings():
    # Lock is three short ascending, cleanly separated pips.
    t = clock(.301)
    x = np.zeros_like(t)
    for i,hz in enumerate((1380,1660,2075)):
        pip = ping(t,hz,.032+.007*i,1.02)+.18*click(t,517+i,.003)
        pip *= np.exp(-(t/(.048+.004*i))**8)
        x += later(pip,.076*i)
    save("LockOn",tail(x,987,.094,.16),.67,1.29)

    # Rear threat: a clamped radio burst that tightens into a fast flutter.
    # Short packets stay distinct from the ascending lock-on confirmation.
    t = clock(.432)
    x = np.zeros_like(t)
    for i,(at,length) in enumerate(((0,.058),(.092,.042),(.169,.035),(.234,.031),(.29,.029))):
        p = TAU*2070*t+.095*band(t,730+i,66,318)
        signal = np.sin(p)+.51*np.sin(p*.503)+.19*np.sin(p*1.99)
        rotor = sample(t,"engineCircular_002",2.80,.6*i)
        pulse = (1-np.exp(-t/.0016))*np.exp(-(t/length)**5)
        air = band(t,741+i,1080,6200)
        burst = (.47*signal+.61*rotor+.11*air)*pulse
        burst += .31*air*env(t,.0007,.007)+.35*click(t,746+i,.004)
        x += later(burst,at)
    save("RearAlert",tail(x,481,.132,.21),.61,1.88)

    # Critical hull: two pressure impacts under the same stressed, resonant drone.
    # The upper layer keeps the pulse audible over a small speaker.
    t = clock(.815)
    shell = sample(t,"impactMetal_003",.87)
    rumble = sample(t,"spaceEngineLow_001",1.97)
    thump = .84*shell+.24*band(t,881,100,572)*env(t,.006,.052)
    x = .59*thump+.61*later(thump,.193)
    x += 1.35*rumble*(env(t,.016,.120)+1.14*later(env(t,.012,.204),.196))
    p = TAU*690*t+.24*np.sin(TAU*39*t)
    whine = np.sin(p)+.38*np.sin(2.017*p)+.21*np.sin(3*p)
    x += .115*band(t,882,270,1360)*env(t,.048,.17)
    x += .27*whine*(env(t,.005,.067)+1.08*later(env(t,.008,.10),.187))
    save("HullLow",tail(x,889,.352,.22),.73,1.80)

    # Heat cutoff: mechanical double lock with an electrical arc between latches.
    t = clock(.415)
    x = sample(t,"mechanical1",1.80)*np.exp(-t/.15)
    p = TAU*2310*t+.60*band(t,982,340,910)
    arc = (.28*np.sin(p)+.27*band(t,983,1902,8653))*env(t,.005,.057)
    x += arc+.41*later(arc,.044)
    latch = sample(t,"clank1",1.52)*np.exp(-t/.116)
    x += later(1.53*latch+.36*sample(t,"impactPlate_medium_001",1.26),.084)
    x += .24*later(band(t,992,2160,8300)*env(t,.007,.042),.145)
    save("GunHot",tail(x,996,.155,.16),.73,1.94)

    # Empty energy: a double cutoff followed by one long valve release.
    t = clock(.664)
    valve = sample(t,"mechanical1",1.67)*np.exp(-t/.075)
    vent = .30*band(t,813,1130,2350)+.23*band(t,814,4120,9000)
    vent *= env(t,.010,.214)*(.91+.09*band(t,815,9,46))
    exhaust = sample(t,"spaceEngineLarge_003",1.32)*env(t,.015,.131)
    stall = .34*band(t,819,552,792)*env(t,.013,.147)
    p = TAU*928*t+.19*band(t,821,95,427)
    trip = (np.sin(p)+.29*np.sin(1.989*p))*env(t,.003,.037)
    x = .76*valve+.27*exhaust+.41*stall+.47*trip+.44*later(trip,.071)
    x += later(vent,.149)
    save("Vent",tail(x,818,.19,.11),.76,1.79)


def interface():
    # A common glassy attack, with distinct cadences for confirmations and recovery.
    def sign(name, notes, length, decay, peak):
        t = clock(length)
        x = .39*click(t,89,.004)+.55*sample(t,"mechanical1",2.78)*np.exp(-t/.026)
        for at,hz in notes:
            z = ping(t,hz,decay)+.28*ping(t,hz*2.995,decay*.57)
            x += later(z,at)
        save(name,tail(x,502,length*.65,.23),peak,1.32)
    sign("Select",[(0,1230)],.104,.019,.66)
    sign("Accept",[(0,831),(.047,1246)],.219,.042,.71)
    sign("Count",[(0,830),(.007,1660)],.245,.064,.71)
    sign("Launch",[(0,1245),(.033,1660),(.08,2490)],.523,.124,.78)
    sign("Checkpoint",[(0,1319),(.039,1976)],.325,.056,.64)
    sign("Lap",[(0,740),(.091,1109),(.167,1480),(.256,2217)],.864,.136,.75)
    sign("Repair",[(0,660),(.045,831),(.091,989),(.139,1319)],.651,.105,.70)
    sign("Ready",[(0,990),(.058,1485),(.108,1980)],.431,.081,.71)
    t = clock(.152)
    dry = sample(t,"mechanical1",2.73)*np.exp(-t/.052)
    save("Dry",dry+.21*body(t,789,274,.012),.69,1.83)
    t = clock(1.035)
    ring = sum(ping(t,hz,.27) for hz in (208,311,623,932,1251))
    hit = .86*sample(t,"thud3",.85)+.36*sample(t,"clank1",1.45)
    hit += .67*body(t,340,64,.134)+.14*later(ring,.019)
    hit += .25*band(t,891,367,3570)*env(t,.021,.104)
    save("TitleHit",tail(hit,892,.75,.36),.76,1.9)

def flight():
    # A soft jet bed. All noise fields and their modulations wrap at the same length.
    for i, (name, duration, low, mid, top, peak) in enumerate([
            ("Cruise",2.5,1,.58,.09,.64), ("Wind",2.75,.21,.60,.32,.59),
            ("Burn",2.25,.89,.95,.26,.77), ("Brake",1.75,.48,.6,.72,.65)]):
        t = clock(duration)
        k = 1020+i*9
        slow = np.tanh(band(t,k,1.4,5.1))
        air = band(t,k+1,132,950)*(1+.08*slow)
        air += .43*band(t,k+2,743,2700)*(1-.11*slow)
        hiss = band(t,k+3,1700,6500)*(1+.21*slow)
        roar = band(t,k+4,60,258)+.34*band(t,k+5,203,465)
        x = low*roar+mid*air+top*hiss
        if name=="Burn":
            x += .46*band(t,k+6,247,467)*(1+.20*band(t,k+7,8,36))
        if name=="Brake":
            x += .28*band(t,k+6,786,1321)
        save(name,x,peak,1.32,loop=True)

    # Ignition transient and speed rush. Drift is shorter with a high fly-by.
    for drift in (True,False):
        t = clock(.512 if drift else .918)
        k = 605 if drift else 620
        rush = band(t,k,109,647)*env(t,.047,.204)
        rush += .79*band(t,k+1,302,3090)*env(t,.056,.189)
        rush += .43*band(t,k+2,3301,9811)*env(t,.099,.178)
        roar = sample(t,"thrusterFire_002",1.24,.91)*env(t,.051,.245)
        hiss = band(t,k+3,893,6515)*env(t,.002,.023)
        x = .64*rush+1.21*roar+.38*hiss+.51*body(t,446,72,.078)
        if drift:
            x += .39*ping(t,1175,.071,.44)+.35*later(ping(t,1760,.050),.057)
            x *= np.clip((.483-t)/.19,0,1)
        else:
            streak = np.sin(bend(t,1250,341,.147)+.66*band(t,k+4,18,119))
            x += .26*streak*env(t,.071,.168)
            x += .45*later(body(t,207,59,.111),.072)
            x += .36*later(rush,.085)
        save("Ignition" if drift else "Afterburn",tail(x,k+5,.256),.78,1.94)
    t = clock(.752)
    x = band(t,721,125,1200)*env(t,.016,.089)+.83*band(t,722,1410,8553)*env(t,.019,.127)
    rng = np.random.default_rng(520)
    for at,hz in zip(rng.uniform(.035,.487,55),rng.uniform(760,3760,55)):
        drop = np.sin(bend(t,hz,hz*1.5,.011))*env(t,.001,.004)
        x += .25*later(drop,at)
    save("Spray",tail(x,727,.54),.69,1.73)


def audition(path):
    """37 menu sounds on one 42 s timeline. Full default effects / engine volumes."""
    mix = np.zeros_like(clock(42))
    def play(at, name, gain, seconds=None, ambient=False):
        with wave.open(str(OUT/(name+".wav"))) as pcm:
            x = np.frombuffer(pcm.readframes(pcm.getnframes()),"<i2")/32768
        if seconds:
            x = x[:round(seconds*RATE)]
            x[:960] *= np.linspace(0,1,960)
            x[-4800:] *= np.linspace(1,0,4800)
        start = round(at*RATE)
        mix[start:start+len(x)] += x*gain*(.85 if ambient else .81)

    # Hit then destruction. Use the relative levels of the in-race mix.
    for at in (.13,.34,.55):
        play(at,"Tag",.86 if at<.55 else .6)
    play(.55,"Break",.82)
    for at in (1.6,1.89,2.18):
        play(at,"Contact",.97 if at<2 else .68)
    play(2.18,"Blast",1)
    play(4.48,"HullHit",.63)
    play(5.08,"Crash",.78)
    play(6.12,"RearAlert",.68)
    play(6.88,"RearAlert",.68)
    play(7.72,"HullLow",.68)
    play(8.9,"GunHot",.68)
    play(9.68,"Vent",.68)
    play(10.72,"LockOn",.84)
    play(11.36,"Dry",.30)
    play(12,"Repair",.4)
    play(12.98,"Ready",.56)
    # Hangar order, NOVA-A to TITAN-B.
    # The 12-shot burst lives only in this off-line mix.
    train = np.zeros_like(clock(.696))
    for i in range(12):
        cue = ("ShotRAPID","RapidB","RapidC")[i%3]
        with wave.open(str(OUT/(cue+".wav"))) as pcm:
            data = np.frombuffer(pcm.readframes(pcm.getnframes()),"<i2")/32768
        at = i*round(.05*RATE)
        train[at:at+len(data)] += data
    burst = np.round(32767*master(train,.73,.12))/32768
    start = round(14.1*RATE)
    mix[start:start+len(burst)] += burst*.59*.81
    for at,key in [(15.3,"HEAVY"),(16.48,"PULSE"),(17.61,"FOCUS"),(18.6,"WIDE"),
                   (18.94,"WIDE"),(19.8,"ECHO"),(21.73,"FLUX"),(22.86,"SURGE"),(23.18,"SURGE")]:
        play(at,"Shot"+key,.59)
    play(19.8,"BeamStart",.49)
    play(24,"Cruise",.32,1.55,True)
    play(24.64,"Wind",.26,1.27,True)
    play(25.80,"Afterburn",.84)
    play(26.03,"Burn",.42,1.56,True)
    play(27.63,"Brake",.26,1.07,True)
    play(28.76,"Ignition",.60)
    play(29.79,"Spray",.80)
    play(30.98,"Gate",.94)
    for at,name,gain in [(32.45,"TitleHit",.85),(34,"Select",.32),(34.51,"Accept",.32),
                         (35.33,"Count",.24),(36.33,"Count",.24),(37.33,"Count",.24),
                         (38.33,"Launch",.24),(39.53,"Checkpoint",.50),(40.45,"Lap",.24)]:
        play(at,name,gain)
    assert np.max(np.abs(mix)) < .98
    with wave.open(str(path),"wb") as dst:
        dst.setparams((1,2,RATE,0,"NONE","NONE"))
        dst.writeframes(np.round(32767*mix).astype("<i2").tobytes())

if __name__ == "__main__":
    ring()
    impacts()
    shots()
    warnings()
    interface()
    flight()
