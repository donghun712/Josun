"""Create reversible, measured game mixes from user MP3s; never rewrite the originals.

Loop boundaries are signal-assisted edits, NOT an ear-verified musical/bar alignment.
Keep the manifest and request a listening review before treating these as final masters.
"""
import hashlib
import json
import math
from pathlib import Path
import re
import subprocess
import sys

import numpy as np

ROOT = Path(__file__).resolve().parents[1]
FFMPEG = ROOT / 'Tools/AudioReviewDependencies/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe'
DESTINATION = ROOT / 'Assets/_Project/Resources/PrototypeAudio/StageMusic'
REPORTS = ROOT / 'Reports/StageMusic_20261023'
RATE = 44100
TARGET_LUFS = -18.0
MAX_TRUE_PEAK = -1.5
TRACKS = [
    # Conservative shelves only; instrument/cultural authenticity remains unverified.
    ('Snow', Path('C:/Users/nkehd/Downloads/Across_the_Frozen_Pass.mp3'), 24., 40., 132., 149., None),
    ('Palace', Path('C:/Users/nkehd/Downloads/보이지_않는_칼날.mp3'), 12., 28., 138., 157., (80., -2.)),
    ('Naval', Path('C:/Users/nkehd/Downloads/Iron_Shell_Upon_The_Tide.mp3'), 12., 28., 116., 134., (90., -1.5)),
]


def run(arguments, data=None):
    result = subprocess.run([str(FFMPEG), '-hide_banner', '-nostdin'] + arguments,
                            input=data, capture_output=True)
    if result.returncode:
        raise RuntimeError(result.stderr.decode('utf-8', errors='replace')[-3000:])
    return result


def measure(samples):
    result = run(['-f', 'f32le', '-ar', str(RATE), '-ac', '2', '-i', 'pipe:0',
                  '-af', 'loudnorm=I=-18:LRA=11:TP=-1.5:print_format=json', '-f', 'null', '-'],
                 np.asarray(samples, dtype='<f4').tobytes())
    stats = json.loads(re.findall(r'\{\s*"input_i".*?\}', result.stderr.decode(), re.S)[-1])
    return {'integratedLufs': float(stats['input_i']), 'truePeakDbtp': float(stats['input_tp']),
            'loudnessRangeLu': float(stats['input_lra'])}


def features(samples, start, duration=3.):
    section = samples[round(start*RATE):round((start+duration)*RATE):4].astype(np.float64)
    spectrum = abs(np.fft.rfft(section.mean(axis=1) * np.hanning(len(section))))**2
    hz = np.fft.rfftfreq(len(section), 4/RATE)
    edges = [30, 80, 160, 320, 640, 1280, 2560, 5120, 10000]
    bands = np.array([spectrum[(hz >= a) & (hz < b)].sum() for a, b in zip(edges[:-1], edges[1:])])
    bands /= max(bands.sum(), 1e-15)
    rms_db = 10*np.log10(max(float(np.mean(section**2)), 1e-15))
    return bands, rms_db


def choose_boundaries(samples, start_min, start_max, end_min, end_max):
    # Compare three-second entry/exit texture and energy, not guessed BPM or instruments.
    entries = [(t, features(samples, t)) for t in np.arange(start_min, start_max, .25)]
    exits = [(t, features(samples, t-3.)) for t in np.arange(end_min, end_max, .25)]
    candidates = []
    for start, (a, a_db) in entries:
        for end, (b, b_db) in exits:
            score = abs(a_db-b_db) + 6*float(np.abs(a-b).sum())
            candidates.append((score, float(start), float(end), abs(a_db-b_db)))
    return min(candidates)


def level_slowly(samples):
    # No fast compressor or beat pumping: bounded +/-3dB with a 12s moving average.
    count = len(samples)//RATE
    values = np.array([10*np.log10(max(float(np.mean(samples[i*RATE:(i+1)*RATE].astype(np.float64)**2)), 1e-15)) for i in range(count)])
    smoothed = np.convolve(np.pad(values, (6, 6), mode='edge'), np.ones(13)/13, mode='valid')
    reference = float(np.median(smoothed[25:min(140, count)]))
    gain_db = np.clip((reference-smoothed)*.45, -3., 3.)
    # Preserve the intended entry/exit, rather than raising near-silence or tails.
    gain_db[:8] = np.linspace(0, gain_db[8], 8)
    gain = np.interp(np.arange(len(samples))/RATE, np.arange(count)+.5, gain_db)
    return (samples * (10**(gain/20))[:, None]).astype(np.float32), reference


def save_wave(path, samples):
    run(['-y', '-f', 'f32le', '-ar', str(RATE), '-ac', '2', '-i', 'pipe:0',
         '-af', 'aresample=dither_method=triangular', '-c:a', 'pcm_s16le', str(path)],
        np.asarray(samples, dtype='<f4').tobytes())
    decoded = run(['-i', str(path), '-f', 'f32le', '-ac', '2', '-ar', str(RATE), 'pipe:1'])
    return np.frombuffer(decoded.stdout, dtype='<f4').reshape(-1, 2)


def prepare(spec):
    name, source, a_min, a_max, b_min, b_max, shelf = spec
    digest = hashlib.sha256(source.read_bytes()).hexdigest()
    arguments = ['-i', str(source), '-vn']
    if shelf:
        arguments += ['-af', f'bass=g={shelf[1]}:f={shelf[0]}:t=q:w=0.707']
    decoded = run(arguments + ['-ac', '2', '-ar', str(RATE), '-f', 'f32le', 'pipe:1'])
    samples = np.frombuffer(decoded.stdout, dtype='<f4').reshape(-1, 2).copy()
    samples, reference = level_slowly(samples)
    score, start, end, energy_difference = choose_boundaries(samples, a_min, a_max, b_min, b_max)
    body = samples[round(start*RATE):round(end*RATE)].copy()
    overlap = 3*RATE
    weight = (.5-.5*np.cos(np.linspace(0, math.pi, overlap)))[:, None]
    blend = body[-overlap:]*(1-weight) + body[:overlap]*weight
    loop = np.concatenate([body[overlap:-overlap], blend]).astype(np.float32)
    # Short entry: original first five seconds, then a three-second transition to
    # the chosen body. End at its exact entry sample, not a forty-second build-up.
    intro = np.concatenate([samples[:5*RATE], samples[5*RATE:8*RATE]*(1-weight) + body[:overlap]*weight]).astype(np.float32)
    ramp = min(round(.015*RATE), len(intro))
    intro[:ramp] *= np.linspace(0, 1, ramp)[:, None]
    before = measure(loop)
    intro_before = measure(intro)
    gain_db = min(TARGET_LUFS-before['integratedLufs'],
                  MAX_TRUE_PEAK-.1-max(before['truePeakDbtp'], intro_before['truePeakDbtp']))
    gain = 10**(gain_db/20)
    loop *= gain
    intro *= gain
    loop_path, intro_path = DESTINATION/f'{name}_Loop.wav', DESTINATION/f'{name}_Intro.wav'
    final_loop = save_wave(loop_path, loop)
    final_intro = save_wave(intro_path, intro)
    measured, intro_measured = measure(final_loop), measure(final_intro)
    seam = float(np.max(abs(final_loop[-1]-final_loop[0])))
    entry_seam = float(np.max(abs(final_intro[-1]-final_loop[0])))
    tail_rms = float(np.sqrt(np.mean(final_loop[-RATE:].astype(np.float64)**2)))
    unchanged = hashlib.sha256(source.read_bytes()).hexdigest() == digest
    if not unchanged or measured['truePeakDbtp'] > MAX_TRUE_PEAK+.05 or intro_measured['truePeakDbtp'] > MAX_TRUE_PEAK+.05:
        raise RuntimeError(f'{name}: source integrity / output peak guard failed')
    if abs(measured['integratedLufs']-TARGET_LUFS) > .35 or tail_rms < .001 or seam > .05 or entry_seam > .05:
        raise RuntimeError(f'{name}: loudness / cyclic seam guard failed: {measured}, seam={seam}, entry={entry_seam}, tail={tail_rms}')
    return {'theme': name, 'source': str(source), 'sourceSha256': digest, 'sourceUnchanged': unchanged,
            'introAsset': intro_path.relative_to(ROOT).as_posix(), 'loopAsset': loop_path.relative_to(ROOT).as_posix(),
            'introSha256': hashlib.sha256(intro_path.read_bytes()).hexdigest(),
            'loopSha256': hashlib.sha256(loop_path.read_bytes()).hexdigest(),
            'sampleRate': RATE, 'channels': 2, 'pcmBits': 16,
            'introSeconds': len(intro)/RATE, 'loopSeconds': len(loop)/RATE,
            'sourceLoopStartSeconds': start, 'sourceLoopEndSeconds': end,
            'crossfadeSeconds': overlap/RATE, 'introCrossfadeStartsSeconds': 5., 'boundaryTextureScore': score,
            'boundaryRmsDifferenceDbBeforeCrossfade': energy_difference,
            'lowShelf': None if shelf is None else {'frequencyHz': shelf[0], 'gainDb': shelf[1]},
            'slowLevelGainLimitDb': 3., 'slowLevelReferenceDbfs': reference, 'normalizationGainDb': gain_db,
            'finalLoop': measured, 'finalIntro': intro_measured,
            'loopBoundarySampleStep': seam, 'introBoundarySampleStep': entry_seam,
            'loopLastSecondRmsDbfs': 20*math.log10(max(tail_rms, 1e-12)),
            'listeningReviewComplete': False, 'musicalPhraseAlignmentVerified': False}


def main():
    DESTINATION.mkdir(parents=True, exist_ok=True)
    REPORTS.mkdir(parents=True, exist_ok=True)
    rows = []
    for track in TRACKS:
        print('Preparing '+track[0], flush=True)
        result = prepare(track)
        rows.append(result)
        print(json.dumps(result, ensure_ascii=False), flush=True)
    manifest = {'date': '2026-10-23', 'targetLoopLufs': TARGET_LUFS, 'maxTruePeakDbtp': MAX_TRUE_PEAK,
                'sourceFilesOverwritten': False, 'earsVerified': False,
                'limitations': ['Signal-assisted three-second crossfades, not ear-verified musical phrase edits.',
                                'No claim of instrument, melody or historical/cultural authenticity validation.',
                                'Gentle shelf/level changes are reversible game mixes; original MP3s preserved.',
                                'MP3-derived PCM does not recover the original lossy source detail.'], 'tracks': rows}
    (REPORTS/'Preparation.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding='utf-8')
    print('Prepared all three stage music pairs.', flush=True)


if __name__ == '__main__':
    main()
