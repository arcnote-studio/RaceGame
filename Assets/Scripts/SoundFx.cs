using UnityEngine;

// エンジンや操作音は実行時に合成。装備音・加速音は Tools/FlightEffects.py、コース曲と声は Tools/RaceAudio.py、画面別の曲は Tools/MenuMusic.py で事前制作。
public class SoundFx : MonoBehaviour
{
    public GameBootstrap game;

    const int Rate = 22050;
    AudioSource engine, wind, boost, skid, oneShot;
    AudioClip hitClip, beepLow, beepHigh, lapClip, driftBoostClip;
    int lastHits, lastDriftBoosts, lastCount = -1, lastLap;
    AudioSource radio, music;
    AudioClip[] signals;
    AudioClip raceMusic, afterglow, select, confirm;
    AudioClip titleMusic, selectionMusic, optionsMusic;
    RaceHUD hud;
    AudioSource menu, screenMusic;
    bool racing;
    AudioClip secondLap, finalLap, finish;
    float duckUntil;

    // Web 版でも音声、曲、効果音、環境音を別々の音量で扱う。
    public static readonly string[] Channels = { "音楽", "アナウンス", "効果音", "エンジン" };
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
    public string SampleMessage => Blocked ? "音が止まったら「音を戻す」を押してね" :
        Time.unscaledTime < sampleUntil ? message : "音量をえらぶと自動で保存。下のボタンで音を聞けます。";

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
        StopScreenMusic();
        // ポーズ中はゲーム内の時計も止まるので、次の耐久警告までの間隔を保つ。
        ClearWarnings(keepHullTimer:game.Paused);
        shotUntil=ignitionUntil=0;
        lockUntil=0;
        hitDuckUntil=0;
        impactMix=0;
        blastUntil=0;
        StopSample();
        duckUntil = 0;
    }

    // レース曲の再開位置は、ポーズ中に開くオプションの音楽と分けて保持する。
    void PlayMusic(AudioClip clip, bool loop, float volume=0)
    {
        music.Stop();
        music.clip=clip;
        music.loop=loop;
        musicEpoch=Time.time;
        music.volume=volume;
        music.Play();
    }

    void StopScreenMusic()
    {
        if (screenMusic.clip==null) return;
        screenMusic.Stop();
        screenMusic.clip=null;
        screenMusic.volume=0;
    }

    void UpdateScreenMusic()
    {
        // オプションの音量試聴中は、試聴する曲だけを鳴らす。
        if (MusicGain==0 || menu.clip==raceMusic)
        {
            screenMusic.volume=0;
            return;
        }
        bool options=hud.ShowingOptions, title=hud.UsesTitleMusic;
        var wanted=options ? (optionsMusic ??= Read("Transit")) :
            title ? (titleMusic ??= Read("Ignite")) : (selectionMusic ??= Read("GridRush"));
        float dt=Time.unscaledDeltaTime;
        if (screenMusic.clip!=wanted)
        {
            screenMusic.volume=Mathf.MoveTowards(screenMusic.volume,0,dt*2.6f);
            if (screenMusic.volume>0) return;
            screenMusic.Stop();
            screenMusic.clip=wanted;
            screenMusic.Play();
        }
        float gain=MusicGain*(options ? .52f : title ? .68f : .64f);
        if (sampleUntil>0 && menu.clip!=null) gain*=.18f;
        screenMusic.volume=Mathf.MoveTowards(screenMusic.volume,gain,dt*1.65f);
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

    public static readonly string[] Samples = { "加速", "リング", "爆発", "ロック", "耐久低下", "銃の過熱", "加速の過熱", "後ろ注意", "射撃", "的" };

    public void TitleImpact()
    {
        if (Blocked || FxGain<=0) return;
        menu.clip=Read("TitleHit");
        menu.pitch=1;
        menu.volume=FxGain*.85f;
        menu.Play();
    }

    public void PreviewEffect(int id)
    {
        StopSample();
        sampleUntil=Time.unscaledTime+1.8f;
        message=FxGain==0 ? "効果音がオフです" : id==3 ? "ロック音　NOVA-B ／ BOLT-A" : id==8 ? "射撃音　"+ShipSpec.All[game.selected].name :
            id==9 ? "的をこわした音" : id==7 ? "後ろから攻撃が来るよ！" : Samples[id];
        if (FxGain<=0 || Blocked) return;
        menu.clip=id switch {
            0=>burnClip, 1=>gateClip, 2=>explodeClip, 3=>lockTone.clip,
            4=>hullLowClip, 5=>gunHotClip, 6=>boostHotClip, 8=>Shot, 9=>breakClip, _=>rear.clip
        };
        menu.pitch=1;
        menu.volume=id switch { 0=>FxGain*.84f, 1=>FxGain*.94f, 2=>FxGain, 3=>LockVolume, 8=>FxGain*.59f, 9=>FxGain*.82f, _=>WarningGain };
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
            message = "音がすべてオフです。音量をえらんでね。";
        }
    }

    void Sample(int channel)
    {
        StopSample();
        int value = level[channel];
        message = Channels[channel] + (value == 0 ? "　なし" : "   "+(25*value)+"%");
        sampleUntil = Time.unscaledTime+1.8f;
        if (value == 0 || Blocked) return;
        if (channel==0) screenMusic.volume=0;
        menu.clip = channel==0 ? raceMusic : channel==1 ? signals[0] : channel==2 ? Shot : engine.clip;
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
        if (level[0] == 0) music.volume = screenMusic.volume = 0;
        radio.volume = VoiceGain;
        contact.volume = oneShot.volume = gunSrc.volume = thrust.volume = FxGain;
        lockTone.volume = LockVolume;
        warning.volume = WarningGain;
        if (FxGain<=0) ClearWarnings();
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
    float thrustMix, shotUntil, ignitionUntil;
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
    int hitFrame=-1, blastFrame=-1, breakFrame=-1;
    AudioClip[] shots;
    AudioClip targetHitClip, breakClip, explodeClip, dryClip, gateClip, readyClip;
    AudioClip Shot => shots[game.selected];
    int lastShots, lastOverheat, lastDry;

    public void Init(GameBootstrap g)
    {
        game = g;
        hud = GetComponent<RaceHUD>();
        for (int i = 0; i < level.Length; i++)
            level[i] = Mathf.Clamp(PlayerPrefs.GetInt("volume." + i, 4), 0, 4);
        menu = gameObject.AddComponent<AudioSource>();
        menu.playOnAwake = false;
        menu.ignoreListenerPause = true;
        screenMusic = Loop(null, 0);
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
        raceMusic = Read(g.track.Route.music);
        radio.volume = VoiceGain;
        music.volume = MusicGain;
        engine = Loop(AirLoop(Air.Cruise), 0f);
        wind = Loop(AirLoop(Air.Slipstream), 0f);
        boost = Loop(AirLoop(Air.Burn), 0f);
        skid = Loop(AirLoop(Air.Brake), 0f);
        oneShot = gameObject.AddComponent<AudioSource>();
        oneShot.playOnAwake = false;
        hitClip = MakeHit();
        beepLow = MakeBeep(660f, 0.18f);
        beepHigh = MakeBeep(1320f, 0.45f);
        lapClip = MakeChime();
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
        breakClip = Read("Break");
        warning = gameObject.AddComponent<AudioSource>();
        warning.playOnAwake = false;
        rear = gameObject.AddComponent<AudioSource>();
        rear.playOnAwake=false;
        rear.clip=Read("RearAlert");
        hullLowClip = Read("HullLow");
        gunHotClip = Read("GunHot");
        boostHotClip = Read("Vent");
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
    int lastTaken, lastCp, lastCharges, lastRepairs, lastLosses;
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
        if (hit.destroyed && hit.OnShip) PlayBlast(1f);
        else if (hit.destroyed && breakFrame != Time.frameCount)
        {
            breakFrame=Time.frameCount;
            contact.PlayOneShot(breakClip,.82f*ImpactRoom);
        }
        EmphasizeImpact(hit.destroyed && hit.OnShip);
    }

    // 接近音だけは耐久・過熱の順番待ちをしない。同じ連射はまとめて鳴らす。
    AudioSource warning, rear;
    float nextRear, rearUntil;
    float WarningGain => FxGain*.68f;
    AudioClip hullLowClip, gunHotClip, boostHotClip;
    bool gunPending, boostPending;
    float nextHullWarning, warningUntil;
    const float HullInterval=3f;

    void ClearWarnings(bool keepHullTimer=false)
    {
        if (rearUntil>0) rear.Stop();
        nextRear=rearUntil=0;
        if(warning.clip!=null)
        {
            warning.Stop();
            warning.clip=null;
        }
        warningUntil=0;
        if(!keepHullTimer) nextHullWarning=0;
        gunPending=boostPending=false;
    }

    void UpdateWarnings(HoverShip ship)
    {
        var gun=game.cannon;
        bool gunTrip=gun.OverheatCount!=lastOverheat;
        lastOverheat=gun.OverheatCount;
        if(game.phase!=GameBootstrap.Phase.Race || game.player.finished || ship.Recovering || FxGain<=0)
        {
            ClearWarnings();
            return;
        }

        if (ship.Incoming && !ship.RearGuard && Time.time>=nextRear)
        {
            rear.volume=WarningGain;
            rear.Play();
            rearUntil=Time.time+rear.clip.length;
            nextRear=Time.time+.76f;
        }
        gunPending=gun.Overheated && (gunPending || gunTrip);
        boostPending=ship.BoostOverheated && (boostPending || !wasHot);
        if(!ship.LowHull)
        {
            nextHullWarning=0;
            if(warning.clip==hullLowClip)
            {
                warning.Stop();
                warning.clip=null;
                warningUntil=0;
            }
        }
        float now=Time.time;
        if(now<warningUntil) return;
        // 同時なら初回の耐久警告を最優先。繰り返しだけは過熱の通知を待つ。
        bool low=ship.LowHull && now>=nextHullWarning;
        if(low && (nextHullWarning==0 || !(gunPending || boostPending)))
        {
            warning.clip=hullLowClip;
            nextHullWarning=now+HullInterval;
        }
        else if(gunPending)
        {
            warning.clip=gunHotClip;
            gunPending=false;
        }
        else if(boostPending)
        {
            warning.clip=boostHotClip;
            boostPending=false;
        }
        else return;
        warningUntil=now+warning.clip.length+.045f;
        warning.volume=WarningGain;
        warning.Play();
    }

    void UpdateWeapons()
    {
        var gun = game.cannon;
        if (gun != null)
        {
            if (gun.weapon==WeaponSpec.Beam)
            {
                // 射撃音をフレームごとに重ねず、押している間だけ同じ音源を再生する。
                lastShots=gun.ShotsFired;
                bool play=gun.BeamActive && FxGain>0;
                if (play && !gunSrc.isPlaying)
                {
                    gunSrc.clip=Shot;
                    gunSrc.loop=true;
                    gunSrc.Play();
                }
                else if (!play && gunSrc.isPlaying) gunSrc.Stop();
            }
            else if (gun.ShotsFired != lastShots)
            {
                lastShots = gun.ShotsFired;
                gunSrc.pitch = 1 + .025f*Mathf.Sin(lastShots * 2.4f);
                if (FxGain > 0) gunSrc.PlayOneShot(Shot, .59f);
            }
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
    void Ignite(bool gate, float pitch)
    {
        if(FxGain<=0) return;
        thrust.clip=gate ? gateClip : burnClip;
        thrust.pitch=pitch;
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
            PlayMusic(raceMusic,true);
        }
        if (game.player.finished)
        {
            if (finishPlayed)
            {
                // 早めに結果を開いてもゴール曲を最後まで聴かせる。
                if (music.clip==afterglow && Time.time-musicEpoch>=afterglow.length)
                    PlayMusic(Read("Podium"),true);
                return;
            }
            finishPlayed = true;
            lockTone.Stop();
            if (gunSrc.loop) gunSrc.Stop();
            thrust.Stop();
            lockUntil=0;
            Call(finish);
            PlayMusic(afterglow,false,MusicGain*.48f);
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
        if (game.phase==GameBootstrap.Phase.Select || (game.Paused && hud.ShowingOptions))
        {
            UpdateScreenMusic();
            return;
        }
        // カウントダウンと、オプションを閉じた後のポーズ画面には曲を持ち越さない。
        StopScreenMusic();
        if (game.Paused) return;
        ResumeLoops();
        var ship = game.ship;
        float dt = Time.deltaTime;
        float sn = Mathf.Clamp01(ship.Speed / ship.maxSpeed);
        float boostN = Mathf.Clamp01((ship.Speed - ship.maxSpeed) / (ship.boostMaxSpeed - ship.maxSpeed));

        Announce();
        UpdateWarnings(ship);
        bool speaking = Time.time < duckUntil;
        if (Time.time>=hitDuckUntil) impactMix=Mathf.MoveTowards(impactMix,0,dt*6.5f);
        // 三連音が響く間だけ背景と発射音に余裕を作り、最後の音の後で戻す。
        float cue=Mathf.Clamp01((lockUntil-Time.time)*24);
        float alert=Mathf.Clamp01((Mathf.Max(warningUntil,rearUntil)-Time.time)*15);
        // 警告はアナウンス・ロック音から独立させ、その間だけエンジンや曲の音量を下げる。
        warning.volume=WarningGain*(speaking?.77f:1)*(1-.20f*cue)*(1-.14f*impactMix)*(Time.time<rearUntil?.45f:1);
        lockTone.volume=RaceLockVolume;
        // 同時に鳴る銃声と点火音にだけ余裕を作る。単独時の音量は維持する。
        bool gate=ship.GatePasses!=lastGate;
        bool ignite=gate || (ship.Boosting && !wasBoosting);
        // HUDと同じ連続通過数を使う。2個目から半音ずつ上げ、次の単発や手動点火は原音に戻す。
        float pitch=gate && ship.GateStreak>1 ? Mathf.Pow(2f,(ship.GateStreak-1)/12f) : 1f;
        if(ignite) ignitionUntil=Time.time+(gate ? gateClip : burnClip).length/pitch;
        if(game.cannon.ShotsFired!=lastShots || game.cannon.BeamActive) shotUntil=Time.time+Shot.length;
        float overlap=Mathf.Clamp01((Mathf.Min(shotUntil,ignitionUntil)-Time.time)*16);
        float roomForPair=Mathf.Lerp(1,SharedHeadroom,overlap);
        float strength=(ignite ? gate : thrust.clip==gateClip) ? .94f : .84f;
        thrust.volume=FxGain*strength*roomForPair*(1-.32f*alert)*(1-impactMix*.54f)*(1-cue*.44f)*(speaking?.51f:1);
        float bed = (1-alert*.4f) * (1-cue*.33f) * (1-impactMix*.57f) * AmbienceGain * .78f * (finishPlayed ? .17f : speaking ? .43f : 1);
        radio.volume = VoiceGain*Mathf.Lerp(1,SharedHeadroom,cue);
        float mix = finishPlayed ? (music.clip==afterglow ? 1f : .60f)
            : .54f*(1-.38f*alert)*(1-.48f*impactMix)*(1-.30f*cue);
        music.volume = Mathf.MoveTowards(music.volume, MusicGain * mix * (speaking ? .48f : 1), dt*1.3f);
        oneShot.volume = FxGain * (finishPlayed ? .08f : speaking ? .56f : 1);
        gunSrc.volume = oneShot.volume * roomForPair * (1-alert*.40f) * (1-impactMix*.76f) * (1-cue*.44f);
        if (game.cannon.weapon==WeaponSpec.Beam) gunSrc.volume*=.59f;
        contact.volume = FxGain * (finishPlayed ? .08f : speaking ? .68f : 1);

        if (ship.Recovering) bed *= .11f;
        // アクセルを入れた瞬間に持続噴射へ。離すと巡航音に滑らかに戻す。
        float blend=1-Mathf.Exp(-dt*7);
        thrustMix=Mathf.Lerp(thrustMix,ship.Boosting ? 1:0,1-Mathf.Exp(-dt*(ship.Boosting?15:6)));
        engine.pitch=Mathf.Lerp(engine.pitch,.69f+.43f*sn,blend);
        engine.volume=bed*(.115f+.197f*sn)*(1-.73f*thrustMix);
        wind.volume=bed*sn*sn*(.236f-.108f*thrustMix);
        wind.pitch=Mathf.Lerp(wind.pitch,.72f+.41f*sn,blend);
        boost.volume=bed*.54f*thrustMix;
        boost.pitch=Mathf.Lerp(boost.pitch,.82f+.23f*boostN,blend);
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
        if (ship.Recovering) { wasBoosting=false; wasHot=ship.BoostOverheated; return; }
        if (ship.Repairs != lastRepairs)
        {
            lastRepairs=ship.Repairs;
            oneShot.PlayOneShot(lapClip,.35f);
        }
        if (ship.Charges != lastCharges)
        {
            lastCharges=ship.Charges;
            if (!wasHot || ship.BoostOverheated) oneShot.PlayOneShot(readyClip,.56f);
        }
        if (ignite)
        {
            lastGate = ship.GatePasses;
            Ignite(gate,pitch);
        }
        float spray=game.track.DistancePastFalls(ship.Progress);
        if(spray>=0 && spray<48 && lastWaterLap!=game.lap)
        {
            lastWaterLap=game.lap;
            oneShot.PlayOneShot(sprayClip,.8f);
        }
        if (ship.BoostOverheated != wasHot)
        {
            wasHot = ship.BoostOverheated;
            if (!wasHot && !ship.Boosting) oneShot.PlayOneShot(readyClip, .42f);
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

    // 通常推進は低い排気の共鳴、加速中は圧のある広帯域の噴流。固定音程や周期的な音量変調は使わない。
    enum Air { Cruise, Slipstream, Burn, Brake }

    static AudioClip AirLoop(Air kind)
    {
        const int overlap=Rate/8;
        int n=Rate*(kind==Air.Brake?2:3);
        var d=new float[n];
        var rng=new System.Random(831+(int)kind);
        float rumble=0,body=0,jet=0,hiss=0,low=0,turbulence=0,voice=0,previous=0;
        float angle=2*Mathf.PI*(kind==Air.Burn?428:184)/Rate;
        float decay=kind==Air.Burn?.966f:.994f;
        float a=2*decay*Mathf.Cos(angle), b=decay*decay, gain=Mathf.Sin(angle)*(1-decay);
        // 先にフィルタを安定させ、末尾から連続する余剰分を冒頭へ重ねる。
        for(int i=-overlap;i<n+overlap;i++)
        {
            float noise=(float)rng.NextDouble()*2-1;
            turbulence+=.0012f*(noise-turbulence);
            low+=.014f*(noise-low);
            rumble+=.043f*(low-rumble);
            body+=.087f*(noise-body);
            jet+=.29f*(noise-jet);
            hiss+=.72f*(noise-hiss);
            float y=a*voice-b*previous+gain*noise;
            previous=voice;
            voice=y;
            if(i<0) continue;
            float value=kind switch {
                Air.Cruise => (body-rumble)*.41f+(low-turbulence)*1.52f+voice*1.68f,
                Air.Burn => (low-turbulence)*2.7f+(body-low)*1.16f+(jet-body)*.52f+(hiss-jet)*.11f+voice*.7f,
                Air.Brake => (hiss-jet)*.82f+(jet-body)*.51f,
                _ => (jet-body)*.42f+(body-low)*.69f
            };
            value*=1+Mathf.Clamp(turbulence*5,-.17f,.17f);
            if(i<n) d[i]=value;
            else
            {
                float cross=Mathf.SmoothStep(0,1,(i-n)/(float)overlap);
                d[i-n]=Mathf.Sqrt(1-cross)*value+Mathf.Sqrt(cross)*d[i-n];
            }
        }
        float power=0;
        foreach(float v in d) power+=v*v;
        float level=(kind==Air.Burn?.205f:.16f)/Mathf.Sqrt(power/n);
        for(int i=0;i<n;i++)
        {
            float v=d[i]*level;
            d[i]=v/(1+.29f*v*v);
        }
        return Clip(kind.ToString(),d);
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
