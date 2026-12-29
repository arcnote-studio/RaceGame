using UnityEngine;

// 効果音は Tools/FlightEffects.py で事前制作。声やBGMとは別に扱う。
public class SoundFx : MonoBehaviour
{
    public GameBootstrap game;

    AudioClip crashClip, repairClip, beamStart, beamLoop, titleHit;
    AudioClip rapidLoop, rapidEnd;
    bool rapidActive;
    float rapidFollowAt, rapidLastShot;
    const float RapidGain = .32f;
    AudioSource engine, wind, boost, skid, oneShot;
    CrystalEcho echo;
    AudioClip hullMissile, hullBeam, missileHit, beamHit;
    AudioClip hitClip, beepLow, beepHigh, lapClip, driftBoostClip;
    int lastSweep, lastSalvo, lastReport;
    int lastHits, lastDriftBoosts, lastCount = -1, lastLap;
    AudioSource radio, music;
    AudioClip[] signals;
    AudioClip raceMusic, afterglow, select, confirm;
    AudioClip titleMusic, selectionMusic, optionsMusic;
    RaceHUD hud;
    AudioSource menu, screenMusic;
    bool racing;
    AudioClip secondLap, finalLap, finish, enemyDown;
    float downCallAt = -1f;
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
    float musicEpoch;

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
        echo?.Stop();
        loopsPlaying = false;
        engine.Stop(); wind.Stop(); boost.Stop(); skid.Stop();
        music.Stop(); radio.Stop(); oneShot.Stop(); thrust.Stop(); gunSrc.Stop(); contact.Stop(); metal.Stop(); lockTone.Stop();
        StopScreenMusic();
        // ポーズ中はゲーム内の時計も止まるので、次の耐久警告までの間隔を保つ。
        ClearWarnings(keepHullTimer:game.Paused);
        shotUntil=ignitionUntil=0;
        rapidActive=false;
        lockUntil=0;
        hitDuckUntil=0;
        lastRivalImpact=lastHullImpact=-1f;
        impactMix=0;
        blastUntil=0;
        menu.Stop();
        duckUntil = 0;
        downCallAt = -1f;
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
        if (MusicGain==0)
        {
            screenMusic.volume=0;
            return;
        }
        // 各画面の曲と音量を一緒に選ぶ。クラスや候補の変更では再生を続ける。
        (AudioClip wanted, float gainScale) =
            hud.ShowingOptions ? (optionsMusic ??= Read("Transit"), .52f) :
            hud.UsesTitleMusic ? (titleMusic ??= Read("Ignite"), .68f) :
            // モード、コース、機体の選択中は同じ音源を同じ音量で流し続ける。
            (selectionMusic ??= Read("Level2"), .46f);
        float dt=Time.unscaledDeltaTime;
        if (screenMusic.clip!=wanted)
        {
            screenMusic.volume=Mathf.MoveTowards(screenMusic.volume,0,dt*2.6f);
            if (screenMusic.volume>0) return;
            screenMusic.Stop();
            screenMusic.clip=wanted;
            screenMusic.Play();
        }
        float gain=MusicGain*gainScale;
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

    public void TitleImpact()
    {
        if (Blocked || FxGain<=0) return;
        menu.clip=titleHit;
        menu.pitch=1;
        menu.volume=FxGain*.85f;
        menu.Play();
    }

    public void SetLevel(int channel, int steps)
    {
        if(channel==2 || channel==3) echo?.Stop();
        level[channel] = Mathf.Clamp(steps, 0, 4);
        PlayerPrefs.SetInt("volume." + channel, level[channel]);
        PlayerPrefs.Save();
        if (level[0] == 0) music.volume = screenMusic.volume = 0;
        radio.volume = VoiceGain;
        metal.volume = contact.volume = oneShot.volume = gunSrc.volume = thrust.volume = FxGain;
        lockTone.volume = LockVolume;
        warning.volume = WarningGain;
        if (FxGain<=0) ClearWarnings();
        if (level[3] == 0) engine.volume = wind.volume = skid.volume = boost.volume = 0;
        if (channel == 2) menu.Stop();
    }

    public void Click(bool accept = false)
    {
        menu.Stop();
        if (Blocked || FxGain <= 0) return;
        menu.pitch = 1;
        menu.volume = FxGain*.32f;
        menu.clip = accept ? confirm : select;
        menu.Play();
    }
    static AudioClip Read(string cue) => Resources.Load<AudioClip>("RaceAudio/" + cue);

    void LoadAnnouncer()
    {
        var prefix=FlightRewards.Voices[FlightRewards.Voice].prefix;
        AudioClip Voice(string cue) => Read(prefix+cue) ?? Read(cue);
        signals = new[] { Voice("Go"), Voice("One"), Voice("Two"), Voice("Three") };
        secondLap = Voice("SecondLap");
        finalLap = Voice("FinalLap");
        finish = Voice("Finish");
        enemyDown = Voice("EnemyDown");
    }

    public void SelectAnnouncer(int index)
    {
        if (!FlightRewards.ChooseVoice(index)) return;
        radio.Stop();
        radio.clip=null;
        duckUntil=0;
        LoadAnnouncer();
        if (game.CanPause) PrepareStart();
        Click(true);
    }

    // 最初の発音でデコードを始めると、特に「3」だけが表示より遅れやすい。
    internal void PrepareStart()
    {
        static void Prepare(AudioClip clip)
        {
            if (clip!=null && clip.loadState==AudioDataLoadState.Unloaded) clip.LoadAudioData();
        }
        echo ??= new CrystalEcho(gameObject,engine.clip,game.track.CourseId);
        foreach (var call in signals) Prepare(call);
        Prepare(beepLow);
        Prepare(beepHigh);
    }

    void Call(AudioClip clip)
    {
        if (VoiceGain <= 0) return;
        radio.clip = clip;
        radio.Play();
        duckUntil = Time.time + clip.length;
    }
    bool wasBoosting, wasHot;
    float thrustMix, shotUntil, ignitionUntil;
    int lastGate;
    AudioSource thrust;
    AudioClip burnClip, sprayClip;
    AudioSource gunSrc, contact, metal, lockTone;
    float lockUntil;
    float LockVolume => FxGain*.84f;
    // GO と三連音が重なる瞬間は両方に同じ余裕を持たせ、音の強弱の比を保つ。
    const float SharedHeadroom=.76f;
    float RaceLockVolume => LockVolume*(1-.33f*impactMix)*(Time.time<duckUntil ? SharedHeadroom : 1);
    float hitDuckUntil, blastUntil, impactMix;
    float lastRivalImpact=-1f, lastHullImpact=-1f;
    int hitFrame=-1, rivalFrame=-1, blastFrame=-1, breakFrame=-1;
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
        select = Read("Select");
        titleHit = Read("TitleHit");
        confirm = Read("Accept");
        LoadAnnouncer();
        radio = gameObject.AddComponent<AudioSource>();
        music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = radio.playOnAwake = false;
        afterglow = Read("Afterglow");
        raceMusic = Read(g.track.Route.music);
        radio.volume = VoiceGain;
        music.volume = MusicGain;
        engine = Loop(Read("Cruise"), 0f);
        wind = Loop(Read("Wind"), 0f);
        boost = Loop(Read("Burn"), 0f);
        skid = Loop(Read("Brake"), 0f);
        oneShot = gameObject.AddComponent<AudioSource>();
        oneShot.playOnAwake = false;
        hitClip = Read("HullHit");
        hullMissile = Read("HullMissile");
        hullBeam = Read("HullBeam");
        missileHit = Read("MissileHit");
        beamHit = Read("BeamHit");
        crashClip = Read("Crash");
        repairClip = Read("Repair");
        beepLow = Read("Count");
        beepHigh = Read("Launch");
        lapClip = Read("Lap");
        gateClip = Read("Gate");
        burnClip = Read("Afterburn");
        sprayClip = Read("Spray");
        thrust = gameObject.AddComponent<AudioSource>();
        thrust.playOnAwake=false;
        readyClip = Read("Ready");
        driftBoostClip = Read("Ignition");
        gunSrc = gameObject.AddComponent<AudioSource>();
        gunSrc.playOnAwake = false;
        shots = System.Array.ConvertAll(ShipSpec.All, spec => Read("Shot" + spec.Weapon.sound));
        rapidLoop = Read("RapidB");
        rapidEnd = Read("RapidC");
        beamStart = Read("BeamStart");
        beamLoop = Read("ShotECHO");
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
        dryClip = Read("Dry");
        rivalHits = Resources.LoadAll<AudioClip>("RaceAudio/RivalHits");
        flakReportClip = Read("ContactBurst");
        cpClip = Read("Checkpoint");
        contact = gameObject.AddComponent<AudioSource>();
        contact.playOnAwake = false;
        contact.volume = FxGain;
        metal = gameObject.AddComponent<AudioSource>();
        metal.playOnAwake = false;
        metal.volume = FxGain;
        // 命中・爆発の音量とは独立してロックの三連音を鳴らす。
        lockTone = gameObject.AddComponent<AudioSource>();
        lockTone.playOnAwake=false;
        lockTone.clip=Read("LockOn");
        lockTone.volume=LockVolume;
        game.cannon.MissileLocked += PlayLock;
        game.cannon.Confirmed += PlayImpact;
        game.targets.MissileBurst += PlayMissileBurst;
    }

    AudioClip flakReportClip, cpClip;
    AudioClip[] rivalHits;
    int lastPair = -1;
    // 6音から異なる2音を合成した15通り。レースの乱数列とは独立させる。
    readonly System.Random impactRandom = new System.Random();
    int lastTaken, lastCp, lastCharges, lastRepairs, lastLosses, lastGroundHits;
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
    float ImpactRoom => Time.time<blastUntil ? .48f : 1f;

    // 撃墜音はそのままに、すでに鳴っている機銃などの金属音だけを引く。
    float MetalRoom => Mathf.Lerp(1f,.30f,(blastUntil-Time.time)/.12f);

    void MakeBlastRoom(float duration)
    {
        blastUntil=Mathf.Max(blastUntil,Time.time+duration);
        metal.volume=contact.volume*MetalRoom;
    }

    void PlayBlast(float gain)
    {
        if (FxGain<=0 || blastFrame==Time.frameCount) return;
        blastFrame=Time.frameCount;
        contact.PlayOneShot(explodeClip,gain*ImpactRoom);
        echo?.Impact(explodeClip,gain*ImpactRoom);
        MakeBlastRoom(.38f);
    }

    internal void PlayWaterfall()
    {
        if (!Blocked && !game.Paused && !game.ChangingScene && FxGain>0)
            oneShot.PlayOneShot(sprayClip,.66f);
    }

    void PlayMissileBurst()
    {
        if (Blocked || game.Paused || game.ChangingScene || game.phase!=GameBootstrap.Phase.Race) return;
        if (FxGain>0) contact.PlayOneShot(missileHit,.46f*ImpactRoom);
    }

    AudioClip NextRivalHit()
    {
        // 音源をまだ取り込んでいない開発環境でも操作できるようにする。
        if (rivalHits.Length == 0) return targetHitClip;
        int count = rivalHits.Length;
        int pick = impactRandom.Next(lastPair < 0 || count == 1 ? count : count - 1);
        if (lastPair >= 0 && count > 1 && pick >= lastPair) ++pick;
        lastPair = pick;
        return rivalHits[pick];
    }

    // 機銃は50 ms、ビームは100 msごとに重なる。初弾を残して後続音の山を抑える。
    static float RepeatLevel(ref float last, float floor=.25f)
    {
        float level=Mathf.Lerp(floor,1f,(Time.time-last)/.25f);
        last=Time.time;
        return level;
    }

    // 撃墜と同じ音量で短く響かせる。直後の別の爆発には音量の余裕を残す。
    void PlayMissileHit(AudioClip clip)
    {
        float level=ImpactRoom;
        contact.PlayOneShot(clip,level);
        echo?.Impact(clip,level);
        MakeBlastRoom(.28f);
        EmphasizeImpact(true);
    }

    void PlayImpact(HitCue hit)
    {
        if (Blocked || game.Paused || game.ChangingScene) return;
        // 爆発の立ち上がりを避ける。音声は効果音OFFでもアナウンス設定に従う。
        if (hit.OnShip && hit.destroyed && game.cannon.DownCount==1 && VoiceGain>0)
            downCallAt=Time.time+.25f;
        if (FxGain<=0) return;
        // 的は一発で壊れても着弾音を出す。撃墜だけは長い爆発音に置き換える。
        if (game.cannon.weapon.Missile)
        {
            if (hit.OnShip && hit.destroyed)
            {
                PlayBlast(1f);
                EmphasizeImpact(true);
            }
            else if (hitFrame!=Time.frameCount)
            {
                hitFrame=Time.frameCount;
                PlayMissileHit(missileHit);
            }
            return;
        }
        // 同一フレームで的にも機体にも当たった場合、先に鳴った的で機体音を消さない。
        if (hitFrame != Time.frameCount || (hit.OnShip && rivalFrame != Time.frameCount))
        {
            hitFrame=Time.frameCount;
            float gain=.86f;
            var clip=targetHitClip;
            bool metallic=hit.OnShip && game.cannon.weapon!=WeaponSpec.Beam;
            if (hit.OnShip)
            {
                rivalFrame=Time.frameCount;
                clip=metallic ? NextRivalHit() : beamHit;
                // 射撃は金属の余韻が長いので、50 ms間隔では後続を初弾の30%にする。
                gain=.97f*RepeatLevel(ref lastRivalImpact,metallic ? .125f : .25f);
            }
            if (hit.destroyed) gain*=.70f;
            if (metallic) metal.PlayOneShot(clip,gain);
            else contact.PlayOneShot(clip,gain*ImpactRoom);
            if (!hit.destroyed) echo?.Impact(clip,gain*(metallic ? MetalRoom : ImpactRoom));
        }
        if (hit.destroyed && hit.OnShip) PlayBlast(1f);
        else if (hit.destroyed && breakFrame != Time.frameCount)
        {
            breakFrame=Time.frameCount;
            contact.PlayOneShot(breakClip,.82f*ImpactRoom);
            echo?.Impact(breakClip,.82f*ImpactRoom);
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

        if (((ship.Incoming || ship.BaseWarning) && !ship.BarrierActive) && Time.time>=nextRear)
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

    // 発射判定は従来どおり。音は初弾を1回鳴らし、長押し中だけ実録の連射をそのまま繰り返す。
    void UpdateRapid(bool fired)
    {
        var gun = game.cannon;
        if (FxGain <= 0)
        {
            if (rapidActive) gunSrc.Stop();
            rapidActive = false;
            return;
        }
        if (fired)
        {
            rapidLastShot = Time.time;
            if (!rapidActive)
            {
                gunSrc.loop = false;
                gunSrc.pitch = 1f;
                gunSrc.clip = Shot;
                gunSrc.Play();
                rapidFollowAt = Time.time + Shot.length;
                rapidActive = true;
            }
        }
        if (!rapidActive) return;

        // A buffered tap can fire after release. Let its first report finish.
        // Never start a loop from input alone, or continue through a dry trigger.
        bool holding = game.ship.input.fire && !gun.Overheated
            && game.ship.controlEnabled && Time.time - rapidLastShot < .105f;
        if (!holding)
        {
            rapidActive = false;
            if (gunSrc.loop)
            {
                gunSrc.Stop();
                gunSrc.loop = false;
                gunSrc.clip = rapidEnd;
                gunSrc.Play();
                shotUntil = Time.time + rapidEnd.length;
            }
        }
        else if (!gunSrc.loop && Time.time >= rapidFollowAt)
        {
            gunSrc.clip = rapidLoop;
            gunSrc.loop = true;
            gunSrc.Play();
        }
    }

    void UpdateWeapons()
    {
        var gun = game.cannon;
        if (gun != null)
        {
            if (gun.weapon==WeaponSpec.Rapid)
            {
                bool fired = gun.ShotsFired != lastShots;
                lastShots = gun.ShotsFired;
                UpdateRapid(fired);
            }
            else if (gun.weapon==WeaponSpec.Beam)
            {
                // 射撃音をフレームごとに重ねず、押している間だけ同じ音源を再生する。
                lastShots=gun.ShotsFired;
                bool play=gun.BeamActive && FxGain>0;
                if (play && !gunSrc.isPlaying)
                {
                    oneShot.PlayOneShot(beamStart,.49f);
                    echo?.Shot(beamStart,.49f);
                    gunSrc.clip=beamLoop;
                    gunSrc.loop=true;
                    gunSrc.Play();
                }
                else if (!play && gunSrc.isPlaying) gunSrc.Stop();
            }
            else if (gun.ShotsFired != lastShots)
            {
                lastShots = gun.ShotsFired;
                gunSrc.pitch = 1 + .025f*Mathf.Sin(lastShots * 2.4f);
                var clip=Shot;
                if (FxGain > 0)
                {
                    gunSrc.PlayOneShot(clip, .59f);
                    echo?.Shot(clip,.59f,gunSrc.pitch);
                }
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
                // 発射側の武器を使う。自機の装備とは独立。
                if (me.ship.LastHitKind==ImpactKind.Missile) PlayMissileHit(hullMissile);
                else
                {
                    EmphasizeImpact(false);
                    bool beam=me.ship.LastHitKind==ImpactKind.Beam;
                    var clip=beam ? hullBeam : hitClip;
                    float level=(beam ? .86f : .76f)*ImpactRoom*RepeatLevel(ref lastHullImpact);
                    contact.PlayOneShot(clip,level);
                    echo?.Impact(clip,level);
                }
            }
            // チェックポイント通過。周回の音は別に鳴らす。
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
        echo?.Boost(thrust.clip,pitch,gate?.78f:.64f);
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
            downCallAt = -1f;
            lockTone.Stop();
            if (gunSrc.loop) gunSrc.Stop();
            rapidActive=false;
            thrust.Stop();
            lockUntil=0;
            Call(finish);
            PlayMusic(afterglow,false,MusicGain*.48f);
        }
        else if (game.lap > 1 && game.lap != lastLap)
        {
            Call(game.lap == GameBootstrap.Laps ? finalLap : secondLap);
            oneShot.PlayOneShot(lapClip, .24f);
        }
        else if (downCallAt>=0 && Time.time>=downCallAt && Time.time>=duckUntil)
        {
            // 周回コールは最後まで再生し、古くなった通知は持ち越さない。
            downCallAt=-1f;
            if (game.phase==GameBootstrap.Phase.Race && Time.time<game.cannon.DownUntil)
                Call(enemyDown);
        }
        lastLap = game.lap;
    }

    void Update()
    {
        if (game == null || game.ship == null || game.ChangingScene || Blocked) return;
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
        bool ignite=gate || (ship.Boosting && !ship.DriftTurboActive && !wasBoosting);
        // 通過時の音程を使う。赤の残り時間と、今くぐったリングの色は別。
        float pitch=gate ? ship.GatePitch : 1f;
        if(ignite) ignitionUntil=Time.time+(gate ? gateClip : burnClip).length/pitch;
        if(game.cannon.weapon==WeaponSpec.Beam)
        {
            if(game.cannon.BeamActive) shotUntil=Time.time+.065f;
        }
        else if(game.cannon.ShotsFired!=lastShots) shotUntil=Time.time+Shot.length;
        float overlap=Mathf.Clamp01((Mathf.Min(shotUntil,ignitionUntil)-Time.time)*16);
        float roomForPair=Mathf.Lerp(1,SharedHeadroom,overlap);
        // 赤リングは通過音と点火音を同時に鳴らす。重なる2音だけに余裕を持たせる。
        bool gateSound=ignite ? gate : thrust.clip==gateClip;
        float strength=gateSound ? (ship.LastGateSuper ? .62f : .94f) : .84f;
        thrust.volume=FxGain*strength*roomForPair*(1-.32f*alert)*(1-impactMix*.54f)*(1-cue*.44f)*(speaking?.51f:1);
        float bed = (1-alert*.4f) * (1-cue*.33f) * (1-impactMix*.57f) * AmbienceGain * .78f * (finishPlayed ? .17f : speaking ? .43f : 1);
        radio.volume = VoiceGain*Mathf.Lerp(1,SharedHeadroom,cue);
        float mix = finishPlayed ? (music.clip==afterglow ? 1f : .60f)
            : .54f*(1-.38f*alert)*(1-.48f*impactMix)*(1-.30f*cue);
        music.volume = Mathf.MoveTowards(music.volume, MusicGain * mix * (speaking ? .48f : 1), dt*1.3f);
        oneShot.volume = FxGain * (finishPlayed ? .08f : speaking ? .56f : 1);
        gunSrc.volume = oneShot.volume * roomForPair * (1-alert*.40f) * (1-impactMix*.76f) * (1-cue*.44f);
        if (game.cannon.weapon==WeaponSpec.Beam) gunSrc.volume*=.59f;
        else if (game.cannon.weapon==WeaponSpec.Rapid) gunSrc.volume*=RapidGain;
        contact.volume = FxGain * (finishPlayed ? .08f : speaking ? .68f : 1);
        metal.volume = contact.volume*MetalRoom;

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
        echo?.Step(finishPlayed ? null : ship,engine,FxGain*(1-.68f*alert)*(speaking?.46f:1));

        if (finishPlayed) return;
        if (ship.Losses != lastLosses)
        {
            lastLosses = ship.Losses;
            lastTaken = ship.HitsTaken;
            gunSrc.Stop();
            rapidActive=false;
            thrust.Stop();
            EmphasizeImpact(true);
            PlayBlast(1f);
        }
        if(ship.GroundHits!=lastGroundHits)
        {
            lastGroundHits=ship.GroundHits;
            EmphasizeImpact(true);
            PlayBlast(.88f);
        }
        if (ship.Recovering) { wasBoosting=false; wasHot=ship.BoostOverheated; return; }
        if(game.track.CourseId==Track.Night && !game.player.finished)
        {
            // プレイヤーに向かう各斉射の砲声を束ねる。敵機ごと、弾ごとには再生しない。
            if(lastSweep!=ship.LightEntries) oneShot.PlayOneShot(beepHigh,.32f);
            if(lastSalvo!=ship.Salvos) oneShot.PlayOneShot(flakReportClip,.46f);
            else if(lastReport!=ship.Reports) oneShot.PlayOneShot(flakReportClip,.30f);
            lastSalvo=ship.Salvos; lastReport=ship.Reports;
            lastSweep=ship.LightEntries;
        }
        if (ship.RepairPasses != lastRepairs)
        {
            lastRepairs=ship.RepairPasses;
            oneShot.PlayOneShot(repairClip,ship.FullHullBonus?.64f:.53f);
            echo?.Boost(repairClip,1,.53f);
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
            if(gate && ship.LastGateSuper && FxGain>0) oneShot.PlayOneShot(burnClip,.45f);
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
            oneShot.PlayOneShot(crashClip,room*(.5f + ship.Impact * .5f));
        }
        if (ship.DriftBoosts != lastDriftBoosts)
        {
            lastDriftBoosts = ship.DriftBoosts;
            oneShot.PlayOneShot(driftBoostClip, 0.6f);
        }

        UpdateWeapons();
    }
}
