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

    public void SetLevel(int channel, int steps)
    {
        level[channel] = Mathf.Clamp(steps, 0, 4);
        PlayerPrefs.SetInt("volume." + channel, level[channel]);
        PlayerPrefs.Save();
        if (level[0] == 0) music.volume = 0;
        radio.volume = VoiceGain;
        oneShot.volume = gunSrc.volume = FxGain;
        if (level[3] == 0) engine.volume = wind.volume = skid.volume = boost.volume = 0;
    }

    public void Click(bool accept = false)
    {
        if (FxGain > 0) menu.PlayOneShot(accept ? confirm : select, FxGain * .32f);
    }
    static AudioClip Read(string cue) => Resources.Load<AudioClip>("RaceAudio/" + cue);

    void Call(AudioClip clip)
    {
        radio.clip = clip;
        radio.Play();
        duckUntil = Time.time + clip.length;
    }
    bool wasBoosting;
    AudioSource gunSrc;
    AudioClip shotClip, targetHitClip, explodeClip, overheatClip, dryClip;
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
        shotClip = MakeShot();
        targetHitClip = MakeBeep(1800f, 0.05f);
        explodeClip = MakeExplosion();
        overheatClip = MakeAlarm();
        dryClip = MakeBeep(220f, 0.06f);
        shipHitClip = MakeBeep(1100f, 0.06f);
        cpClip = MakeBeep(1568f, 0.2f);
    }

    AudioClip shipHitClip, cpClip;
    int lastShipHits, lastTaken, lastCp;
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
                gunSrc.pitch = Random.Range(.97f, 1.03f) * Mathf.Lerp(1.12f, .71f, (gun.weapon.damage - .8f) / 2.2f);
                gunSrc.PlayOneShot(shotClip, 0.35f);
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

    // 射撃音: 高い音から急に下がる「ピュン」
    static AudioClip MakeShot()
    {
        int n = (int)(Rate * 0.12f);
        var d = new float[n];
        var rnd = new System.Random(13);
        float ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f = Mathf.Lerp(1800f, 300f, t / 0.12f);
            ph += 2f * Mathf.PI * f / Rate;
            float sq = Mathf.Sign(Mathf.Sin(ph)) * 0.35f + Mathf.Sin(ph) * 0.4f;
            float noise = ((float)rnd.NextDouble() * 2f - 1f) * 0.25f * Mathf.Exp(-t * 60f);
            d[i] = (sq + noise) * Mathf.Exp(-t * 28f);
        }
        return Clip("Shot", d);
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
            d[i] = (y * 2.2f * Mathf.Exp(-t * 3.5f) + boom * 0.8f);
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
        a.Play();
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
        if (game == null || game.ship == null || game.Paused) return;
        var ship = game.ship;
        float dt = Time.deltaTime;
        float sn = Mathf.Clamp01(ship.Speed / ship.maxSpeed);
        float boostN = Mathf.Clamp01((ship.Speed - ship.maxSpeed) / (ship.boostMaxSpeed - ship.maxSpeed));

        Announce();
        bool speaking = Time.time < duckUntil;
        float bed = AmbienceGain * (finishPlayed ? .17f : speaking ? .43f : 1);
        radio.volume = VoiceGain;
        float mix = finishPlayed ? 1 : .54f;
        music.volume = Mathf.MoveTowards(music.volume, MusicGain * mix * (speaking ? .48f : 1), dt*1.3f);
        oneShot.volume = gunSrc.volume = FxGain * (finishPlayed ? .08f : speaking ? .56f : 1);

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
