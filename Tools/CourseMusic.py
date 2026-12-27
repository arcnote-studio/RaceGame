"""Race loops from archived WAV masters and user-provided recordings.
Only studio production uses this script. No generation code or models ship with the game.
"""
import argparse
import gc
import hashlib
import json
import os
import re
import shutil
import subprocess
from pathlib import Path
import sys
import tempfile
import time

import numpy as np
import soundfile as sf
from scipy import ndimage, signal

from RaceScore import THEMES
from FlightMusic import BARS

HERE = Path(__file__).resolve().parent
OUTPUT = HERE.parent / "Assets/Resources/RaceAudio"
THEME = {t.name: t for t in THEMES}
SONGS = json.loads((HERE / "CourseMusic.json").read_text(encoding="utf-8-sig"))
PRE = 2  # bars of context on each side of the loop
RATE = 24000


def guide(theme, directory):
    from FlightMusic import render
    render(theme, directory)
    signal_in, sr = sf.read(directory / (theme.name + ".wav"))
    assert sr == RATE and abs(len(signal_in) - BARS * 240 * sr / theme.bpm) < 2
    n = round(len(signal_in) * PRE / BARS)
    padded = np.concatenate([signal_in[-n:], signal_in, signal_in[:n]])
    tmp = directory / "guide.wav"
    sf.write(tmp, padded, sr, subtype="PCM_16")
    return str(tmp), len(padded)/sr


def generate(tracks, app, output):
    os.chdir(app)
    sys.path.insert(0, str(app))
    os.environ.update(HF_HUB_OFFLINE="1", TRANSFORMERS_OFFLINE="1", HF_HUB_DISABLE_TELEMETRY="1",
                      TOKENIZERS_PARALLELISM="false", GRADIO_ANALYTICS_ENABLED="False")
    from acestep.handler import AceStepHandler
    from acestep.inference import GenerationParams, GenerationConfig, generate_music
    import torch
    engine = AceStepHandler()
    status, ok = engine.initialize_service(project_root=str(app), config_path="acestep-v15-turbo",
                    device="cuda", offload_to_cpu=True, offload_dit_to_cpu=False,
                    use_flash_attention=False, compile_model=False)
    if not ok:
        raise RuntimeError(status)
    output.mkdir(parents=True, exist_ok=True)
    for name, key, seed, strength, caption in tracks:
        bpm = SONGS[name].get("render_bpm", SONGS[name]["bpm"])
        dest = output / f"{name}{seed}.wav"
        if dest.exists():
            continue
        print("Rendering", name, seed, flush=True)
        t = time.monotonic()
        with tempfile.TemporaryDirectory(dir=output) as scratch:
            src, seconds = guide(THEME[name], Path(scratch)) if strength else (None, round(56*240/bpm))
            params = GenerationParams(
                task_type="cover" if strength else "text2music", src_audio=src, audio_cover_strength=strength or 1.0,
                caption=caption, lyrics="[Instrumental]", instrumental=True,
                bpm=bpm, timesignature="4", keyscale=key, duration=seconds,
                vocal_language="unknown", inference_steps=8, guidance_scale=1.0, seed=seed,
                thinking=False, use_cot_metas=False, use_cot_caption=False, use_cot_language=False)
            config = GenerationConfig(batch_size=1, seeds=[seed], use_random_seed=False, audio_format="wav")
            result = generate_music(engine, None, params=params, config=config, save_dir=scratch)
            if not result.success:
                raise RuntimeError(result.status_message)
            Path(result.audios[0]["path"]).rename(dest)
            del result
        gc.collect()
        torch.cuda.empty_cache()
        print("Rendered", name, seed, round(time.monotonic()-t, 2), sf.info(dest).duration, flush=True)


def meter(samples, ffmpeg):
    """Measure both channels, including inter-sample peaks."""
    command = [ffmpeg, "-nostdin", "-hide_banner", "-f", "f32le", "-ar", str(RATE),
               "-ac", "2", "-i", "pipe:0", "-af", "ebur128=peak=true", "-f", "null", "-"]
    log = subprocess.run(command, input=samples.astype("<f4").tobytes(),
                         capture_output=True, check=True).stderr.decode(errors="replace")
    summary = log.split("Summary:")[-1]
    iu = float(re.search(r"I:\s*([-\d.]+) LUFS", summary).group(1))
    peak = float(re.search(r"Peak:\s*([-\d.]+) dBFS", summary).group(1))
    return iu, peak


def master(song, original, output, ffmpeg):
    if "recording" in song:
        if hashlib.sha256(original.read_bytes()).hexdigest() != song["sha256"]:
            raise ValueError(f"Recording does not match the saved edit points: {original}")
        # Take only the first audio stream, keeping peaks in floating point until mastering.
        raw = subprocess.check_output([ffmpeg, "-nostdin", "-v", "error", "-i", str(original),
                                       "-map", "0:a:0", "-vn", "-ar", "48000", "-ac", "2", "-f", "f32le", "-"])
        audio, sr = np.frombuffer(raw, dtype="<f4").reshape(-1, 2), 48000
    else:
        audio, sr = sf.read(original, dtype="float32")
    if sr != 48000 or audio.ndim != 2 or audio.shape[1] != 2 or not np.isfinite(audio).all():
        raise ValueError(f"Expected a 48 kHz stereo recording: {original}")
    # A finished loop needs real neighbours on both sides during resampling and filtering.
    prelooped = song.get("prelooped", False)
    pad = sr // 4 if prelooped else 0
    if pad:
        audio = np.pad(audio, ((pad, pad), (0, 0)), mode="wrap")
    x = signal.resample_poly(audio, 1, 2, axis=0)
    x = signal.sosfiltfilt(signal.butter(2, 32, "highpass", fs=RATE, output="sos"), x, axis=0)
    if pad:
        x = x[pad//2:-pad//2]
    # Match a fixed number of full bars. Preserve the attack at the first downbeat.
    start = round(song["start"]*RATE)
    size = round(song["seconds"]*RATE)
    fade = round(song["blend_ms"]*RATE/1000)
    if abs(size - round(song["bars"] * 240 * RATE / song["bpm"])) > 1:
        raise ValueError(f"Loop length and BPM disagree: {original}")
    if prelooped:
        if start or fade or not size <= len(x) <= size + 1:
            raise ValueError(f"Expected a complete loop with no further edits: {original}")
        y = x[:size]  # Odd-length 48 kHz masters may round up by one sample.
    else:
        if not 0 < fade <= start or start + size > len(x) or size <= fade:
            raise ValueError(f"Check edit points: {original}")
        y = x[start:start+size].copy()
        w = np.sin(np.linspace(0, np.pi/2, fade))[:, None]**2
        y[-fade:] += w*(x[start-fade:start]-y[-fade:])
    # Enter on the chorus while keeping the original pickup on later laps.
    entry = song.get("entry_bar", 0)
    if not 0 <= entry < song["bars"]:
        raise ValueError(f"Entry bar is outside the loop: {original}")
    if entry:
        y = np.roll(y, -round(entry * 240 * RATE / song["bpm"]), axis=0)
    # Couple L/R and look through the loop boundary so gain does not reset on lap two.
    iu, _ = meter(y, ffmpeg)
    target = song.get("lufs", -13.1)
    ceiling = -1.65
    y *= 10**((target-iu)/20)
    headroom = 10**(ceiling/20)
    for _ in range(3):
        env = ndimage.maximum_filter1d(np.abs(y).max(axis=1), size=round(.044*RATE), mode="wrap")
        gain = np.minimum(1., headroom/np.maximum(env, 1e-6))
        for duration in (.018, .012):
            gain = ndimage.uniform_filter1d(gain, size=round(duration*RATE), mode="wrap")
        y *= gain[:, None]
        iu, peak = meter(y, ffmpeg)
        if iu >= target-.2:
            break
        y *= 10**(min(target-iu, 1.7)/20)
    else:
        iu, peak = meter(y, ffmpeg)
    y *= 10**(min(target-iu, ceiling-peak)/20)
    pcm = np.rint(32767*y).astype("<i2")
    if not np.isfinite(y).all() or np.max(abs(y)) >= 1 or pcm.std()<100:
        raise ValueError(f"Check final level: {original}")
    sf.write(output, pcm, RATE, subtype="PCM_16")
    iu, peak = meter(pcm.astype(float)/32768, ffmpeg)
    seconds = round(len(pcm)/RATE, 3)
    jump = np.max(np.abs(pcm[0].astype(float)-pcm[-1]))/32768
    print(f"{output.stem:12} {seconds:6.2f}s {iu:5.1f} LUFS {peak:5.1f} dBTP boundary {jump:.4f}", flush=True)


def main():
    cli = argparse.ArgumentParser(description="Produce race loops from the archived stereo recordings.")
    cli.add_argument("--source", type=Path, required=True, help="Folder with original WAVs and supplied recordings")
    cli.add_argument("--ace-root", type=Path, help="Regenerate missing takes offline with the ACE-Step venv")
    cli.add_argument("--ffmpeg", default="ffmpeg")
    cli.add_argument("--output", type=Path, default=OUTPUT)
    cli.add_argument("--track", choices=list(SONGS), action="append", help="Process only named tracks (repeatable)")
    args = cli.parse_args()
    songs = SONGS
    if any(s.get("strength") and name not in THEME for name, s in songs.items()):
        raise ValueError("Missing guide score.")
    if args.track:
        songs = {name: songs[name] for name in args.track}
    source = args.source.resolve()
    output = args.output.resolve()
    prism = songs.get("Refraction")
    if prism and prism.get("composer") == "PrismMusic":
        from PrismMusic import render as render_prism
        recording = source / f"Refraction{prism['seed']}.wav"
        if not recording.exists():
            source.mkdir(parents=True, exist_ok=True)
            render_prism(recording)
    if args.ace_root:
        tracks = [(name, s["key"], s["seed"], s["strength"], s["caption"])
                  for name, s in songs.items() if not s.get("composer") and "recording" not in s]
        if tracks:
            generate(tracks, args.ace_root.resolve(), source)
    files = {name: source / (song.get("recording") or f"{name}{song['seed']}.wav")
             for name, song in songs.items()}
    for name, path in files.items():
        if not path.is_file():
            raise FileNotFoundError(path)
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as d:
        for name, song in songs.items():
            master(song, files[name], Path(d) / (name + ".wav"), args.ffmpeg)
        for name in songs:
            shutil.copyfile(Path(d) / (name + ".wav"), output / (name + ".wav"))


if __name__ == "__main__":
    main()
