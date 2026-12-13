using UnityEngine;

// エンジンや操作音は実行時に合成。装備音・加速音は Tools/FlightEffects.py、曲と声は Tools/RaceAudio.py で事前制作。
public class SoundFx : MonoBehaviour
{
    public GameBootstrap game;

    const int Rate = 22050;
    AudioSource engine, wind, boost, skid, oneShot;
    AudioClip hitClip, beepLow, beepHigh, lapClip, boostStartClip, driftBoostClip;
    int lastHits, lastDriftBoosts, lastCount = -1, lastLap;
    AudioSource radio, music;
    AudioClip[] signals;
    AudioClip updraft, afterglow, select, confirm;
    AudioSource menu;
    bool racing;
    AudioClip secondLap, finalLap, finish;
    float duckUntil;

    // Web 版でも音声、曲、効果音、環境音を別々の音量で扱う。
    public static readonly string[] Channels = { "MUSIC", "VOICE", "EFFECTS", "ENGINE" };
    readonly int[] level = new int[4];
    float MusicGain => .65f * level[0] / 4;
    float VoiceGain => .76f * level[1] / 4;
    float FxGain => .81f * level[2] / 4;
    float AmbienceGain => .85f * level[3] / 4;
    public int Level(int channel) => level[channel];

    // リスナー全体の Pause とブラウザ側の再開を二重に使わない。
    // 長い音の位置はゲーム内の時計から復元し、短い効果音は持ち越さない。
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int RG_AudioStatus();
#endif
    public bool Blocked { get; private set; }
    bool loopsPlaying;
    float musicEpoch, sampleUntil;
    string message;
    public string SampleMessage => Blocked ? "Tap RESTORE AUDIO to reconnect." :
        Time.unscaledTime < sampleUntil ? message : "Tap a level to hear a sample. Levels are saved.";

    public bool PollInterruption()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        int state = RG_AudioStatus();
        bool stopped = (state & 2) != 0;
        Blocked = (state & 1) != 0;
        if (stopped) game.Interrupt();
        return stopped;
#else
        return false;
#endif
    }

    public void Silence()
    {
        loopsPlaying = false;
        engine.Stop(); wind.Stop(); boost.Stop(); skid.Stop();
        music.Stop(); radio.Stop(); oneShot.Stop(); thrust.Stop(); gunSrc.Stop(); contact.Stop(); lockTone.Stop();
        lockUntil=0;
        hitDuckUntil=0;
        impactMix=0;
        blastUntil=0;
        StopSample();
        duckUntil = 0;
    }

    void ResumeLoops()
    {
        if (loopsPlaying) return;
        loopsPlaying = true;
        engine.Play(); wind.Play(); boost.Play(); skid.Play();
        if (music.clip == null) return;
        float at = Mathf.Max(0,Time.time-musicEpoch);
        if (!music.loop && at >= music.clip.length) return;
        music.time = Mathf.Repeat(at,music.clip.length);
        music.Play();
    }

    public void StopSample()
    {
        menu.Stop();
        menu.clip = null;
        sampleUntil = 0;
    }

    public static readonly string[] Samples = { "BOOST", "GATE", "BLAST", "LOCK TEST" };

    public void PreviewEffect(int id)
    {
        StopSample();
        sampleUntil=Time.unscaledTime+1.8f;
        message=FxGain==0 ? "EFFECTS   OFF" : id==3 ? "LOCK   /   NOVA-B  +  BOLT-A" : Samples[id];
        if (FxGain<=0 || Blocked) return;
        menu.clip=id switch { 0=>burnClip, 1=>gateClip, 2=>explodeClip, _=>lockTone.clip };
        menu.pitch=1;
        menu.volume=id switch { 0=>FxGain*.84f, 1=>FxGain*.94f, 2=>FxGain, _=>LockVolume };
        menu.Play();
    }

    public void RestoreAudio()
    {
        Silence();
        int channel = System.Array.FindIndex(level, value => value > 0);
        if (channel >= 0) Sample(channel);
        else
        {
            sampleUntil = Time.unscaledTime+3;
            message = "All channels are off. Choose a level.";
        }
    }

    void Sample(int channel)
    {
        StopSample();
        int value = level[channel];
        message = Channels[channel] + (value == 0 ? "   OFF" : "   "+(25*value)+"%");
        sampleUntil = Time.unscaledTime+1.8f;
        if (value == 0 || Blocked) return;
        menu.clip = channel==0 ? updraft : channel==1 ? signals[0] : channel==2 ? Shot : engine.clip;
        menu.pitch = channel==3 ? 1.12f : 1;
        menu.volume = channel==0 ? MusicGain*.54f : channel==1 ? VoiceGain :
            channel==2 ? FxGain*.59f : AmbienceGain*.36f;
        menu.Play();
    }

    public void SetLevel(int channel, int steps)
    {
        level[channel] = Mathf.Clamp(steps, 0, 4);
        PlayerPrefs.SetInt("volume." + channel, level[channel]);
        PlayerPrefs.Save();
        if (level[0] == 0) music.volume = 0;
        radio.volume = VoiceGain;
        contact.volume = oneShot.volume = gunSrc.volume = thrust.volume = FxGain;
        lockTone.volume = LockVolume;
        if (level[3] == 0) engine.volume = wind.volume = skid.volume = boost.volume = 0;
        Sample(channel);
    }

    public void Click(bool accept = false)
    {
        StopSample();
        if (Blocked || FxGain <= 0) return;
        menu.pitch = 1;
        menu.volume = FxGain*.32f;
        menu.clip = accept ? confirm : select;
        menu.Play();
    }
    static AudioClip Read(string cue) => Resources.Load<AudioClip>("RaceAudio/" + cue);

    void Call(AudioClip clip)
    {
        if (VoiceGain <= 0) return;
        radio.clip = clip;
        radio.Play();
        duckUntil = Time.time + clip.length;
    }
    bool wasBoosting, wasHot;
    int lastGate, lastWaterLap;
    AudioSource thrust;
    AudioClip burnClip, sprayClip;
    AudioSource gunSrc, contact, lockTone;
    float lockUntil;
    float LockVolume => FxGain*.84f;
    // GO と三連音が重なる瞬間は両方に同じ余裕を持たせ、音の強弱の比を保つ。
    const float SharedHeadroom=.76f;
    float RaceLockVolume => LockVolume*(1-.33f*impactMix)*(Time.time<duckUntil ? SharedHeadroom : 1);
    float hitDuckUntil, blastUntil, impactMix;
    int hitFrame=-1, blastFrame=-1;
    AudioClip[] shots;
    AudioClip targetHitClip, explodeClip, overheatClip, dryClip, gateClip, readyClip;
    AudioClip Shot => shots[game.selected];
    int lastShots, lastOverheat, lastDry;

    public void Init(GameBootstrap g)
    {
        game = g;
        for (int i = 0; i < level.Length; i++)
            level[i] = Mathf.Clamp(PlayerPrefs.GetInt("volume." + i, 4), 0, 4);
        menu = gameObject.AddComponent<AudioSource>();
        menu.playOnAwake = false;
        menu.ignoreListenerPause = true;
        select = MakeBeep(784f,.056f);
        confirm = MakeBeep(1175f,.105f);
        signals = new[] { Read("Go"), Read("One"), Read("Two"), Read("Three") };
        secondLap = Read("SecondLap");
        finalLap = Read("FinalLap");
        finish = Read("Finish");
        radio = gameObject.AddComponent<AudioSource>();
        music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = radio.playOnAwake = false;
        afterglow = Read("Afterglow");
        updraft = Read("Updraft");
        radio.volume = VoiceGain;
        music.volume = MusicGain;
        engine = Loop(MakeEngine(), 0f);
        wind = Loop(MakeNoise(2f, 0.08f, 1), 0f);
        boost = Loop(MakeBoostLoop(), 0f);
        skid = Loop(MakeSkid(), 0f);
        oneShot = gameObject.AddComponent<AudioSource>();
        oneShot.playOnAwake = false;
        hitClip = MakeHit();
        beepLow = MakeBeep(660f, 0.18f);
        beepHigh = MakeBeep(1320f, 0.45f);
        lapClip = MakeChime();
        boostStartClip = Read("Ignition");
        gateClip = Read("Gate");
        burnClip = Read("Afterburn");
        sprayClip = Read("Spray");
        thrust = gameObject.AddComponent<AudioSource>();
        thrust.playOnAwake=false;
        readyClip = Read("Ready");
        driftBoostClip = MakeWhoosh(0.35f, 0.6f);
        gunSrc = gameObject.AddComponent<AudioSource>();
        gunSrc.playOnAwake = false;
        shots = System.Array.ConvertAll(ShipSpec.All, spec => Read("Shot" + spec.Weapon.sound));
        targetHitClip = Read("Tag");
        explodeClip = Read("Blast");
        overheatClip = Read("Vent");
        dryClip = MakeBeep(220f, 0.06f);
        shipHitClip = Read("Contact");
        cpClip = MakeBeep(1568f, 0.2f);
        contact = gameObject.AddComponent<AudioSource>();
        contact.playOnAwake = false;
        contact.volume = FxGain;
        // 命中・爆発の音量とは独立してロックの三連音を鳴らす。
        lockTone = gameObject.AddComponent<AudioSource>();
        lockTone.playOnAwake=false;
        lockTone.clip=Read("LockOn");
        lockTone.volume=LockVolume;
        game.cannon.RivalLocked += PlayLock;
        game.cannon.Confirmed += PlayImpact;
    }

    AudioClip shipHitClip, cpClip;
    int lastTaken, lastCp, lastRepairs, lastLosses, lastRestarts;
    bool finishPlayed;

    void PlayLock()
    {
        if (Blocked || game.Paused || game.ChangingScene || game.phase != GameBootstrap.Phase.Race || FxGain<=0) return;
        lockUntil=Time.time+lockTone.clip.length;
        lockTone.volume=RaceLockVolume;
        if (Time.time<duckUntil) radio.volume=VoiceGain*SharedHeadroom;
        lockTone.Play();
        gunSrc.volume=Mathf.Min(gunSrc.volume,FxGain*.56f);
    }

    // 短い間だけ発射音、走行音とBGMを引き、徐々に戻す。ユーザー設定と声のレベルは保つ。
    void EmphasizeImpact(bool blast)
    {
        if (FxGain<=0) return;
        impactMix=1;
        hitDuckUntil=Mathf.Max(hitDuckUntil,Time.time+(blast ? .24f : .096f));
        gunSrc.volume=Mathf.Min(gunSrc.volume,FxGain*.24f);
    }

    // 同時撃破や至近の被弾でも、大きい音の先頭を重ねない。命中の後に爆発の山を作る。
    float ImpactRoom => Time.time<blastUntil ? .54f : 1f;

    void PlayBlast(float gain)
    {
        if (FxGain<=0 || blastFrame==Time.frameCount) return;
        blastFrame=Time.frameCount;
        contact.PlayOneShot(explodeClip,gain*ImpactRoom);
        blastUntil=Time.time+.23f;
    }

    void PlayImpact(HitCue hit)
    {
        if (Blocked || game.Paused || game.ChangingScene || FxGain<=0) return;
        if (hitFrame != Time.frameCount)
        {
            hitFrame=Time.frameCount;
            float gain=(hit.OnShip ? .97f : .86f)*(hit.destroyed ? .82f : 1f);
            contact.PlayOneShot(hit.OnShip ? shipHitClip : targetHitClip,gain*ImpactRoom);
        }
        if (hit.destroyed) PlayBlast(hit.OnShip ? 1f : .93f);
        EmphasizeImpact(hit.destroyed);
    }

    void UpdateWeapons()
    {
        var gun = game.cannon;
        if (gun != null)
        {
            if (gun.ShotsFired != lastShots)
            {
                lastShots = gun.ShotsFired;
                gunSrc.pitch = 1 + .025f*Mathf.Sin(lastShots * 2.4f);
                if (FxGain > 0) gunSrc.PlayOneShot(Shot, .59f);
            }
            if (gun.OverheatCount != lastOverheat) { lastOverheat = gun.OverheatCount; oneShot.PlayOneShot(overheatClip, 0.5f); }
            if (gun.DryFires != lastDry) { lastDry = gun.DryFires; oneShot.PlayOneShot(dryClip, 0.3f); }
        }
        var me = game.player;
        if (me != null)
        {
            // 撃たれた
            if (me.ship.HitsTaken != lastTaken)
            {
                lastTaken=me.ship.HitsTaken;
                EmphasizeImpact(false);
                contact.PlayOneShot(hitClip,.63f*ImpactRoom);
            }
            // チェックポイント通過（順位がよいほど高い音）
            if (me.cp != lastCp)
            {
                lastCp = me.cp;
                if (me.cp % GameBootstrap.CpPerLap != 0 && !me.finished) oneShot.PlayOneShot(cpClip, 0.5f);
            }
        }
    }

    // 加速を連打した時も噴射の頭を重ねない。加速中のゲート通過はゲート音を優先。
    void Ignite(bool gate)
    {
        if(FxGain<=0) return;
        thrust.clip=gate ? gateClip : burnClip;
        thrust.Play();
    }

    AudioSource Loop(AudioClip clip, float vol)
    {
        var a = gameObject.AddComponent<AudioSource>();
        a.clip = clip;
        a.loop = true;
        a.volume = vol;
        a.playOnAwake = false;
        return a;
    }

    void Announce()
    {
        int signal = game.Signal;
        if (signal >= 0 && signal != lastCount)
        {
            Call(signals[signal]);
            oneShot.PlayOneShot(signal == 0 ? beepHigh : beepLow, .24f);
        }
        lastCount = signal;
        if (game.phase == GameBootstrap.Phase.Race && !racing)
        {
            racing = true;
            music.clip = updraft;
            music.loop = true;
            music.volume = 0;
            musicEpoch = Time.time;
            music.Play();
        }
        if (game.player.finished)
        {
            if (finishPlayed) return;
            finishPlayed = true;
            lockTone.Stop();
            thrust.Stop();
            lockUntil=0;
            Call(finish);
            music.Stop();
            music.loop = false;
            music.clip = afterglow;
            musicEpoch = Time.time;
            music.volume = MusicGain * .48f;
            music.Play();
        }
        else if (game.lap > 1 && game.lap != lastLap)
        {
            Call(game.lap == GameBootstrap.Laps ? finalLap : secondLap);
            oneShot.PlayOneShot(lapClip, .19f);
        }
        lastLap = game.lap;
    }

    void Update()
    {
        if (game == null || game.ship == null || game.ChangingScene || Blocked) return;
        if (sampleUntil > 0 && Time.unscaledTime >= sampleUntil) StopSample();
        if (game.Paused || game.phase == GameBootstrap.Phase.Select) return;
        ResumeLoops();
        var ship = game.ship;
        float dt = Time.deltaTime;
        float sn = Mathf.Clamp01(ship.Speed / ship.maxSpeed);
        float boostN = Mathf.Clamp01((ship.Speed - ship.maxSpeed) / (ship.boostMaxSpeed - ship.maxSpeed));

        Announce();
        bool speaking = Time.time < duckUntil;
        if (Time.time>=hitDuckUntil) impactMix=Mathf.MoveTowards(impactMix,0,dt*6.5f);
        // 三連音が響く間だけ背景と発射音に余裕を作り、最後の音の後で戻す。
        float cue=Mathf.Clamp01((lockUntil-Time.time)*24);
        lockTone.volume=RaceLockVolume;
        float strength=thrust.clip==gateClip ? .94f : .84f;
        thrust.volume=FxGain*strength*(1-impactMix*.54f)*(1-cue*.44f)*(speaking?.51f:1);
        float bed = (1-cue*.33f) * (1-impactMix*.57f) * AmbienceGain * .78f * (finishPlayed ? .17f : speaking ? .43f : 1);
        radio.volume = VoiceGain*Mathf.Lerp(1,SharedHeadroom,cue);
        float mix = finishPlayed ? 1 : .54f*(1-.48f*impactMix)*(1-.30f*cue);
        music.volume = Mathf.MoveTowards(music.volume, MusicGain * mix * (speaking ? .48f : 1), dt*1.3f);
        oneShot.volume = FxGain * (finishPlayed ? .08f : speaking ? .56f : 1);
        gunSrc.volume = oneShot.volume * (1-impactMix*.76f) * (1-cue*.44f);
        contact.volume = FxGain * (finishPlayed ? .08f : speaking ? .68f : 1);

        if (ship.Recovering) bed *= .11f;
        // エンジン: 待機中も小さく鳴り、速いほど高く・大きく
        engine.pitch = Mathf.Lerp(engine.pitch, 0.55f + sn * 0.85f + boostN * 0.35f, 1f - Mathf.Exp(-6f * dt));
        engine.volume = bed * (0.18f + sn * 0.17f);
        wind.volume = Mathf.Lerp(wind.volume, bed * (sn * sn * 0.35f + boostN * 0.15f), 1f - Mathf.Exp(-4f * dt));
        wind.pitch = 0.8f + sn * 0.5f;
        boost.volume = Mathf.Lerp(boost.volume, ship.Boosting ? bed * .35f : 0f, 1f - Mathf.Exp(-10f * dt));
        boost.pitch = 0.9f + boostN * 0.3f;
        float skidTarget = ship.Drifting ? 0.28f : (ship.Braking && ship.Speed > 20f ? 0.12f : 0f);
        skid.volume = Mathf.Lerp(skid.volume, skidTarget * bed, 1f - Mathf.Exp(-12f * dt));
        skid.pitch = 0.8f + sn * 0.4f;

        if (finishPlayed) return;
        if (ship.Losses != lastLosses)
        {
            lastLosses = ship.Losses;
            lastTaken = ship.HitsTaken;
            gunSrc.Stop();
            thrust.Stop();
            EmphasizeImpact(true);
            PlayBlast(1f);
        }
        if (ship.Recovering) { wasBoosting=false; return; }
        if (ship.Restarts != lastRestarts)
        {
            lastRestarts=ship.Restarts;
            oneShot.PlayOneShot(boostStartClip,.52f);
        }
        if (ship.Repairs != lastRepairs)
        {
            lastRepairs=ship.Repairs;
            oneShot.PlayOneShot(lapClip,.35f);
        }
        if (ship.GatePasses != lastGate)
        {
            lastGate = ship.GatePasses;
            Ignite(true);
        }
        else if (ship.Boosting && !wasBoosting) Ignite(false);
        float spray=game.track.DistancePastFalls(ship.Progress);
        if(spray>=0 && spray<48 && lastWaterLap!=game.lap)
        {
            lastWaterLap=game.lap;
            oneShot.PlayOneShot(sprayClip,.8f);
        }
        if (ship.BoostOverheated != wasHot)
        {
            wasHot = ship.BoostOverheated;
            if (wasHot) oneShot.PlayOneShot(overheatClip, .56f);
            else if (!ship.Boosting) oneShot.PlayOneShot(readyClip, .42f);
        }
        wasBoosting = ship.Boosting;

        if (ship.WallHits != lastHits)
        {
            lastHits = ship.WallHits;
            float room=impactMix>0 ? .46f : 1;
            oneShot.PlayOneShot(hitClip,room*(.5f + ship.Impact * .5f));
        }
        if (ship.DriftBoosts != lastDriftBoosts)
        {
            lastDriftBoosts = ship.DriftBoosts;
            oneShot.PlayOneShot(driftBoostClip, 0.6f);
        }

        UpdateWeapons();
    }

    // ---------------- 波形づくり ----------------

    static AudioClip Clip(string name, float[] data)
    {
        // Web Audio の加算時にも余裕を残す。小さい波形の音量は上げない。
        float peak=0;
        foreach (var v in data) peak=Mathf.Max(peak,Mathf.Abs(v));
        if (peak>.91f)
            for (int i=0;i<data.Length;i++) data[i] *= .91f/peak;
        var c = AudioClip.Create(name, data.Length, 1, Rate, false);
        c.SetData(data, 0);
        return RaceArt.Own(c);
    }

    // エンジン: 低い音の倍音を重ねた「うなり」。1秒でちょうど繰り返すように整数Hzで作る
    static AudioClip MakeEngine()
    {
        int n = Rate;
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float v = 0f;
            for (int h = 1; h <= 8; h++)
                v += Mathf.Sin(2f * Mathf.PI * 80f * h * t + h * 0.7f) / h;
            v += 0.5f * Mathf.Sin(2f * Mathf.PI * 120f * t);   // 5度上の音で厚みを出す
            v += 0.3f * Mathf.Sin(2f * Mathf.PI * 241f * t);   // わずかにずらしてうねらせる
            float am = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 20f * t);
            d[i] = v * am * 0.22f;
        }
        return Clip("Engine", d);
    }

    // ノイズ（風切り音など）。lp が小さいほどこもった音
    static AudioClip MakeNoise(float seconds, float lp, int seed)
    {
        int n = (int)(Rate * seconds);
        var d = new float[n];
        var rnd = new System.Random(seed);
        float y = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = (float)rnd.NextDouble() * 2f - 1f;
            y += (x - y) * lp;
            d[i] = y * 2.5f;
        }
        // つなぎ目が目立たないよう端をなめらかに
        int fade = Rate / 20;
        for (int i = 0; i < fade; i++)
        {
            float a = i / (float)fade;
            d[n - fade + i] = Mathf.Lerp(d[n - fade + i], d[i], a);
        }
        return Clip("Noise", d);
    }

    // ブースト: 高めのノイズ + ジェットっぽい音
    static AudioClip MakeBoostLoop()
    {
        int n = Rate;
        var d = new float[n];
        var rnd = new System.Random(3);
        float y = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float x = (float)rnd.NextDouble() * 2f - 1f;
            y += (x - y) * 0.35f;
            float tone = Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.25f + Mathf.Sin(2f * Mathf.PI * 495f * t) * 0.15f;
            d[i] = (y * 0.8f + tone) * (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 30f * t));
        }
        return Clip("BoostLoop", d);
    }

    // ドリフト: 「シャー」という擦れる音
    static AudioClip MakeSkid()
    {
        int n = Rate;
        var d = new float[n];
        var rnd = new System.Random(5);
        float y = 0f, prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float x = (float)rnd.NextDouble() * 2f - 1f;
            y += (x - y) * 0.6f;
            float hp = y - prev; // 高い成分だけ残す
            prev = y;
            float wob = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 13f * t);
            d[i] = (hp * 1.2f + Mathf.Sin(2f * Mathf.PI * 1200f * t) * 0.08f) * wob;
        }
        return Clip("Skid", d);
    }

    // 壁ヒット: ドンという低音 + ガシャッというノイズ
    static AudioClip MakeHit()
    {
        int n = (int)(Rate * 0.4f);
        var d = new float[n];
        var rnd = new System.Random(9);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Exp(-t * 12f);
            float thump = Mathf.Sin(2f * Mathf.PI * (90f - t * 100f) * t) * Mathf.Exp(-t * 9f);
            float crash = ((float)rnd.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 25f);
            d[i] = (thump * 0.9f + crash * 0.6f) * env * 1.2f;
        }
        return Clip("Hit", d);
    }

    static AudioClip MakeBeep(float freq, float len)
    {
        int n = (int)(Rate * len);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Clamp01(t * 200f) * Mathf.Clamp01((len - t) * 20f);
            d[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f * env;
        }
        return Clip("Beep", d);
    }

    // 周回: 3音のチャイム
    static AudioClip MakeChime()
    {
        float[] notes = { 880f, 1109f, 1319f };
        int n = (int)(Rate * 0.9f);
        var d = new float[n];
        for (int k = 0; k < notes.Length; k++)
        {
            int start = (int)(Rate * 0.12f * k);
            for (int i = start; i < n; i++)
            {
                float t = (i - start) / (float)Rate;
                d[i] += Mathf.Sin(2f * Mathf.PI * notes[k] * t) * Mathf.Exp(-t * 5f) * 0.3f;
            }
        }
        return Clip("Chime", d);
    }

    // シュッという加速音（音の高さが上がっていくノイズ）
    static AudioClip MakeWhoosh(float len, float bright)
    {
        int n = (int)(Rate * len);
        var d = new float[n];
        var rnd = new System.Random(11);
        float y = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float p = t / len;
            float x = (float)rnd.NextDouble() * 2f - 1f;
            y += (x - y) * Mathf.Lerp(0.05f, bright, p);
            float env = Mathf.Sin(Mathf.PI * Mathf.Min(1f, p * 1.3f));
            d[i] = (y * 2f + Mathf.Sin(2f * Mathf.PI * (200f + 600f * p) * t) * 0.2f) * env;
        }
        return Clip("Whoosh", d);
    }
}
