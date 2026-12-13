using UnityEngine;

// エンジンや操作音は波形合成。英語のコールとゴール曲は Tools/RaceAudio.py で事前制作。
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
        music.Stop(); radio.Stop(); oneShot.Stop(); gunSrc.Stop();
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
        oneShot.volume = gunSrc.volume = FxGain;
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
    bool wasBoosting;
    AudioSource gunSrc;
    AudioClip snap, pulse, surge, targetHitClip, explodeClip, overheatClip, dryClip;
    AudioClip Shot => game.cannon.weapon.damage < 1.2f ? snap : game.cannon.weapon.damage < 2 ? pulse : surge;
    int lastShots, lastTargetHits, lastDestroyed, lastOverheat, lastDry;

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
        boostStartClip = MakeWhoosh(0.5f, 0.35f);
        driftBoostClip = MakeWhoosh(0.35f, 0.6f);
        gunSrc = gameObject.AddComponent<AudioSource>();
        gunSrc.playOnAwake = false;
        snap = MakeShot(0);
        pulse = MakeShot(1);
        surge = MakeShot(2);
        targetHitClip = MakeBeep(1800f, 0.05f);
        explodeClip = MakeExplosion();
        overheatClip = MakeAlarm();
        dryClip = MakeBeep(220f, 0.06f);
        shipHitClip = MakeBeep(1100f, 0.06f);
        cpClip = MakeBeep(1568f, 0.2f);
    }

    AudioClip shipHitClip, cpClip;
    int lastShipHits, lastTaken, lastCp, lastRepairs, lastLosses, lastRestarts;
    bool finishPlayed;

    void UpdateWeapons()
    {
        var gun = game.cannon;
        var tg = game.targets;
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
            if (gun.ShipHits != lastShipHits) { lastShipHits = gun.ShipHits; oneShot.PlayOneShot(shipHitClip, 0.35f); }
        }
        var me = game.player;
        if (me != null)
        {
            // 撃たれた
            if (me.ship.HitsTaken != lastTaken) { lastTaken = me.ship.HitsTaken; oneShot.PlayOneShot(hitClip, 0.3f); }
            // チェックポイント通過（順位がよいほど高い音）
            if (me.cp != lastCp)
            {
                lastCp = me.cp;
                if (me.cp % GameBootstrap.CpPerLap != 0 && !me.finished) oneShot.PlayOneShot(cpClip, 0.5f);
            }
        }
        if (tg != null)
        {
            if (tg.PlayerHits != lastTargetHits) { lastTargetHits = tg.PlayerHits; oneShot.PlayOneShot(targetHitClip, 0.25f); }
            if (tg.PlayerDestroyed != lastDestroyed) { lastDestroyed = tg.PlayerDestroyed; oneShot.PlayOneShot(explodeClip, 0.8f); }
        }
    }

    // アーケード用の発射音。低いパルスに短い金属的な立ち上がりと空気の余韻を重ねる。
    // 連射の速い機体ほど短くし、音程が長く滑る波形を使わない。
    static AudioClip MakeShot(int weight)
    {
        int n = (int)(Rate*(.113f+.047f*weight));
        var d = new float[n];
        var rnd = new System.Random(730+weight);
        float low=0, mid=0, last=0;
        float root = 158f-29f*weight;
        const float tau = 2*Mathf.PI;
        for (int i=0;i<n;i++)
        {
            float t=i/(float)Rate;
            float noise=(float)rnd.NextDouble()*2-1;
            low += (noise-low)*.081f;
            mid += (noise-mid)*.52f;
            float env=Mathf.Exp(-t*(42-8*weight));
            float phase=tau*(root*t+1.68f*(1-Mathf.Exp(-121*t)));
            float body=Mathf.Sin(phase)+.43f*Mathf.Sin(2*phase+.13f)+.19f*Mathf.Sin(3*phase);
            float ring=Mathf.Sin(phase*3.41f+1.65f*Mathf.Sin(phase*1.97f)*Mathf.Exp(-t*96));
            float strike=(noise-last)*Mathf.Exp(-210*t)+1.11f*(mid-low)*Mathf.Exp(-t*78);
            float tail=(mid-low)*.45f*env+low*.65f*Mathf.Exp(-t*28);
            float mix=body*.89f*env+ring*.57f*Mathf.Exp(-t*69)+strike*.87f+tail;
            d[i]=Mathf.Clamp01(i/8f)*Mathf.Clamp01((n-i)/340f)*mix/(.83f+Mathf.Abs(mix));
            last=noise;
        }
        return Clip("Arc pulse "+weight,d);
    }

    // 爆発: 低いドーンと長めのノイズ
    static AudioClip MakeExplosion()
    {
        int n = (int)(Rate * 1.0f);
        var d = new float[n];
        var rnd = new System.Random(17);
        float y = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float x = (float)rnd.NextDouble() * 2f - 1f;
            y += (x - y) * Mathf.Lerp(0.5f, 0.03f, Mathf.Clamp01(t * 2f));
            float boom = Mathf.Sin(2f * Mathf.PI * (70f - t * 40f) * t) * Mathf.Exp(-t * 5f);
            float mix = y*1.54f*Mathf.Exp(-t*4.5f)+boom*.81f;
            d[i] = .94f*mix/(1f+.70f*Mathf.Abs(mix));
        }
        return Clip("Explosion", d);
    }

    // オーバーヒート: ピピピッ
    static AudioClip MakeAlarm()
    {
        int n = (int)(Rate * 0.5f);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            bool on = Mathf.Repeat(t, 0.16f) < 0.1f;
            d[i] = on ? Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 990f * t)) * 0.25f : 0f;
        }
        return Clip("Alarm", d);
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
        float bed = AmbienceGain * .78f * (finishPlayed ? .17f : speaking ? .43f : 1);
        radio.volume = VoiceGain;
        float mix = finishPlayed ? 1 : .54f;
        music.volume = Mathf.MoveTowards(music.volume, MusicGain * mix * (speaking ? .48f : 1), dt*1.3f);
        oneShot.volume = gunSrc.volume = FxGain * (finishPlayed ? .08f : speaking ? .56f : 1);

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
            oneShot.PlayOneShot(explodeClip,.81f);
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
        if (ship.Boosting && !wasBoosting) oneShot.PlayOneShot(boostStartClip, 0.6f);
        wasBoosting = ship.Boosting;

        if (ship.WallHits != lastHits)
        {
            lastHits = ship.WallHits;
            oneShot.PlayOneShot(hitClip, 0.5f + ship.Impact * 0.5f);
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
