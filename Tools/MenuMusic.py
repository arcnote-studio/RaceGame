"""SKY GUN RACE 画面別BGM。ゲームの起動・ビルドに Python は不要。

選択画面共通の Level2.wav は支給音源のため、この生成・編集処理の対象外。

python Tools/MenuMusic.py <48 kHz原音のディレクトリ>
初めて生成する場合は ACE-Step 1.5 の環境で --ace-root <導入先> も指定。
生成時の環境差で拍がずれた場合は、各曲の切り出し位置を再確認する。
"""
import argparse
from pathlib import Path

import numpy as np
from scipy import signal
import soundfile as sf

OUTPUT = Path(__file__).resolve().parents[1] / "Assets/Resources/RaceAudio"
RATE = 24000
# ローカルの text2music。参照音声、追加学習、歌声、外部サンプルは使わない。
# 依頼したテンポと実音のテンポは異なるため、編集には下の実測値を使用。
SONGS = {
    # Skybound と Victory Lap。Unityでの参照名を維持。
    "Ignite": (184, "E minor", 73, 921801,
        "Instrumental, 184 BPM, high speed futuristic arcade racing game soundtrack, electric "
        "guitar and synthesizer. Future racing title anthem. A dramatic pickup explodes into a "
        "massive singable twin electric guitar hook, bright octave jumps, rapid glittering "
        "synth arpeggios, thick driving rhythm guitars and punchy double kick rock drums. "
        "Heroic, turbocharged, exhilarating sky launch. Full band throughout, immediate hook, "
        "clear wide mix."),
    "Podium": (164, "A major", 82, 921806,
        "Instrumental, 164 BPM, high speed futuristic arcade racing game soundtrack, electric "
        "guitar and synthesizer. Triumphant racing victory theme, celebratory melodic guitar "
        "harmonies and shimmering synth chords, lively octave bass groove, rapid crisp drums, "
        "feel-good bright pop punk and electronic dance rock. Catchy ascending refrain, "
        "energetic from the opening bar. Full band throughout, immediate hook, clear wide mix."),
    "Transit": (120, "D minor", 77, 328919,
        "Instrumental futuristic racing menu soundtrack, sophisticated melodic deep electronic "
        "house, smooth spacey chill groove at 120 BPM, crisp metallic drum machine with "
        "syncopated hi hats, warm round synth bass, soft electric piano seventh chords and "
        "delayed clean guitar harmonics alternating with delicate cascading plucked synth "
        "sequences. Memorable short phrases with breathing space, smooth airy stereo, hypnotic "
        "steady pulse."),

}


def generate(missing, root):
    import os
    import sys

    os.chdir(root)
    sys.path.insert(0, str(root))
    os.environ.update(HF_HUB_OFFLINE="1", TRANSFORMERS_OFFLINE="1",
                      HF_HUB_DISABLE_TELEMETRY="1", GRADIO_ANALYTICS_ENABLED="False")
    from acestep.handler import AceStepHandler
    from acestep.inference import GenerationParams, GenerationConfig, generate_music

    engine = AceStepHandler()
    status, ok = engine.initialize_service(
        project_root=str(root), config_path="acestep-v15-turbo", device="cuda",
        offload_to_cpu=True, offload_dit_to_cpu=False, use_flash_attention=False,
        compile_model=False)
    if not ok:
        raise RuntimeError(status)
    for title, dest in missing.items():
        bpm, key, seconds, seed, prompt = SONGS[title]
        params = GenerationParams(
            task_type="text2music", caption=prompt, lyrics="[Instrumental]",
            instrumental=True, bpm=bpm, timesignature="4", keyscale=key,
            duration=seconds, vocal_language="unknown", inference_steps=8,
            guidance_scale=1.0, seed=seed, thinking=False, use_cot_metas=False,
            use_cot_caption=False, use_cot_language=False)
        config = GenerationConfig(batch_size=1, seeds=[seed], use_random_seed=False,
                                  audio_format="wav")
        dest.parent.mkdir(parents=True, exist_ok=True)
        result = generate_music(engine, None, params=params, config=config,
                                save_dir=str(dest.parent))
        if not result.success:
            raise RuntimeError(result.status_message)
        Path(result.audios[0]["path"]).rename(dest)


def crossfade(tail, lead):
    w = np.sin(np.linspace(0, np.pi/2, len(tail)))[:, None] ** 2
    tail += w * (lead - tail)


def loop(x, bpm, start, measures, overlap):
    """頭のキックを残し、直前の残響だけを終端に重ねる。単位は秒、4/4小節、ms。"""
    i = round(start * RATE)
    n = round(measures * 240 * RATE / bpm)
    k = round(overlap * RATE / 1000)
    if i < k or i+n > len(x):
        raise ValueError("音源の長さを確認してください")
    y = x[i:i+n].copy()
    crossfade(y[-k:], x[i-k:i])
    return y


def tame_peaks(y, rms):
    """ステレオ共通の先読みゲイン。頭と末尾をつないだ状態でピーク処理。"""
    from scipy.ndimage import maximum_filter1d, uniform_filter1d
    y *= rms / np.mean(y*y)**.5
    # 10 ms前から減衰し、50 msかけて戻す。過渡音以外の音量は保つ。
    peak = np.max(np.abs(y), axis=1)
    peak = maximum_filter1d(peak, size=1441, origin=480, mode="wrap")
    gain = np.minimum(1, .80 / np.maximum(peak, 1e-6))
    return y*uniform_filter1d(gain, size=481, mode="wrap")[:, None]


def master(title, path):
    x, sr = sf.read(path)
    if sr != 48000 or x.ndim != 2 or x.shape[1] != 2:
        raise ValueError(f"{path} は 48 kHz ステレオの原音が必要です")
    x = signal.resample_poly(x, 1, 2, axis=0)
    hp = signal.butter(2, 28, "highpass", fs=RATE, output="sos")
    x = signal.sosfiltfilt(hp, x, axis=0)
    if title == "Ignite":
        # ロゴが合わさる0.46秒に10.678秒の頭拍を合わせる。
        y = .90 * tame_peaks(loop(x, 180, 10.218, 32, 70), .187)
    elif title == "Podium":
        # イントロを省き、ギターとシンセの主部を32小節。
        y = .96 * tame_peaks(loop(x, 166, 15.305, 32, 73), .190)
    elif title == "Transit":
        y = loop(x, 120, 16, 24, 82)
        y *= .84 / np.abs(y).max()
    else:
        raise ValueError(title)
    sf.write(OUTPUT / (title + ".wav"), y, RATE, subtype="PCM_16")
    print(title, f"{len(y)/RATE:.3f}s RMS {20*np.log10(np.mean(y*y)**.5):.2f} dBFS")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("--ace-root", type=Path)
    args = parser.parse_args()
    paths = {k: args.source.resolve() / f"{k}{v[3]}.wav" for k, v in SONGS.items()}
    missing = {k: p for k, p in paths.items() if not p.is_file()}
    if missing:
        if not args.ace_root:
            parser.error("原音がありません。生成するには --ace-root を指定してください")
        generate(missing, args.ace_root.resolve())
    for name, path in paths.items():
        master(name, path)
