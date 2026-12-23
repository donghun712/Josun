"""Read-only measurements for supplied music. Never writes to source or game audio."""
import argparse
import hashlib
import json
import math
from pathlib import Path
import re
import subprocess

import numpy as np

ROOT = Path(__file__).resolve().parents[1]
FFMPEG = ROOT / 'Tools/AudioReviewDependencies/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe'
SOURCES = [
    ('snow', Path('C:/Users/nkehd/Downloads/Across_the_Frozen_Pass.mp3')),
    ('palace', Path('C:/Users/nkehd/Downloads/보이지_않는_칼날.mp3')),
    ('naval', Path('C:/Users/nkehd/Downloads/Iron_Shell_Upon_The_Tide.mp3')),
]

def run(args):
    result = subprocess.run([str(FFMPEG), '-hide_banner', '-nostdin'] + args,
                            capture_output=True, check=False)
    if result.returncode:
        raise RuntimeError(result.stderr.decode('utf-8', errors='replace')[-2000:])
    return result

def db(value):
    return float(20 * np.log10(max(float(value), 1e-12)))

def rms(samples):
    return float(np.sqrt(np.mean(np.asarray(samples, dtype=np.float64) ** 2)))

def rounded(value):
    return round(float(value), 3)

def spectrum(samples, rate):
    mono = samples.mean(axis=1)
    size, hop = 2048, 256
    windows = np.lib.stride_tricks.sliding_window_view(mono, size)[::hop]
    stereo_windows = np.lib.stride_tricks.sliding_window_view(samples, size, axis=0)[::hop]
    window = np.hanning(size)
    frequencies = np.fft.rfftfreq(size, 1 / rate)
    total = np.zeros(size // 2 + 1)
    flux, centroids = [], []
    previous = None
    for offset in range(0, len(windows), 512):
        magnitude = np.abs(np.fft.rfft(windows[offset:offset+512] * window, axis=1))
        power = magnitude ** 2
        stereo_power = np.abs(np.fft.rfft(stereo_windows[offset:offset+512] * window, axis=2)) ** 2
        total += stereo_power.sum(axis=(0,1))
        centroids.extend(((power * frequencies).sum(axis=1) / np.maximum(power.sum(axis=1), 1e-20)).tolist())
        before = np.vstack([magnitude[0] if previous is None else previous, magnitude[:-1]])
        # Onset envelope is an indicator, not a genre/meter/instrument classifier.
        flux.extend(np.maximum(magnitude-before, 0).sum(axis=1).tolist())
        previous = magnitude[-1]
    bands = [(20,80), (80,250), (250,1000), (1000,4000), (4000,10000)]
    denominator = max(total[(frequencies >= 20) & (frequencies < 10000)].sum(), 1e-20)
    balance = {f'{a}-{b}Hz': rounded(100*total[(frequencies >= a) & (frequencies < b)].sum()/denominator) for a,b in bands}
    envelope = np.asarray(flux)
    envelope = np.maximum(envelope - np.median(envelope), 0)
    envelope /= max(envelope.std(), 1e-8)
    envelope -= envelope.mean()
    fft_size = 1 << (2*len(envelope)-1).bit_length()
    transformed = np.fft.rfft(envelope, n=fft_size)
    correlation = np.fft.irfft(abs(transformed)**2, n=fft_size)[:len(envelope)]
    correlation /= np.arange(len(envelope), 0, -1)
    correlation /= max(correlation[0], 1e-12)
    frame_rate = rate / hop
    peaks = []
    for lag in range(int(frame_rate*60/180), int(frame_rate*60/60)+1):
        if correlation[lag] >= correlation[lag-1] and correlation[lag] > correlation[lag+1]:
            peaks.append({'bpm': rounded(60*frame_rate/lag), 'autocorrelation': rounded(correlation[lag])})
    peaks.sort(key=lambda row: row['autocorrelation'], reverse=True)
    return {'energyBandPercent': balance, 'bandMethod':'Summed left/right STFT power, 20Hz-10kHz denominator; not perceived loudness or an instrument classifier.', 'powerWeightedCentroidHz': rounded(np.mean(centroids)),
            'tempoCandidates': peaks[:6], 'tempoCaveat': 'Onset periodicity only; half/double tempo and ornamental subdivisions can dominate. Not a confirmed BPM or meter.'}

def analyse(name, path, destination):
    before_hash = hashlib.sha256(path.read_bytes()).hexdigest()
    decoded = run(['-i', str(path), '-vn', '-ac', '2', '-ar', '22050', '-f', 'f32le', 'pipe:1'])
    samples = np.frombuffer(decoded.stdout, dtype='<f4').reshape(-1, 2)
    rate = 22050
    duration = len(samples) / rate
    loudness = run(['-i', str(path), '-vn', '-af', 'loudnorm=I=-20:LRA=11:TP=-1:print_format=json', '-f', 'null', '-'])
    log = loudness.stderr.decode('utf-8', errors='replace')
    match = re.findall(r'\{\s*"input_i".*?\}', log, re.S)
    measured = json.loads(match[-1])
    chunk = rate // 4
    count = len(samples) // chunk
    quarter_rms = np.sqrt(np.mean(samples[:count*chunk].reshape(count, chunk, 2).astype(np.float64)**2, axis=(1,2)))
    quarter_db = 20*np.log10(np.maximum(quarter_rms, 1e-12))
    def edge_silence(threshold, reverse=False):
        values = quarter_db[::-1] if reverse else quarter_db
        indices = np.flatnonzero(values > threshold)
        return rounded((len(values) if len(indices)==0 else indices[0])*.25)
    by_segment = []
    for start in range(0, math.ceil(duration), 15):
        end = min(start+15, duration)
        by_segment.append({'start':start, 'end':rounded(end), 'rmsDbfs':rounded(db(rms(samples[int(start*rate):int(end*rate)])))})
    tail = [{'start':rounded(max(0,duration-second-1)), 'rmsDbfs':rounded(db(rms(samples[max(0,len(samples)-(second+1)*rate):len(samples)-second*rate])))} for second in reversed(range(12))]
    active = quarter_db[quarter_db > max(-55, float(np.percentile(quarter_db,90))-25)]
    row = {'theme':name, 'source':str(path), 'sha256':before_hash, 'durationSeconds':rounded(duration),
           'channels':2, 'analysisSampleRate':rate,
           'originalAudioStream':next((line.strip() for line in decoded.stderr.decode('utf-8', errors='replace').splitlines() if 'Audio:' in line), ''),
           'integratedLufs':float(measured['input_i']), 'truePeakDbtp':float(measured['input_tp']),
           'loudnessRangeLu':float(measured['input_lra']), 'globalRmsDbfs':rounded(db(rms(samples))),
           'activeQuarterSecondPercentilesDbfs':{str(p):rounded(np.percentile(active,p)) for p in [10,50,90]},
           'stereoCorrelation':rounded(np.corrcoef(samples[::4].T)[0,1]),
           'leadingBelowMinus45DbfsSeconds':edge_silence(-45),
           'trailingBelowMinus45DbfsSeconds':edge_silence(-45,True),
           'leadingBelowMinus60DbfsSeconds':edge_silence(-60),
           'trailingBelowMinus60DbfsSeconds':edge_silence(-60,True),
           'firstFiveSecondsRmsDbfs':rounded(db(rms(samples[:5*rate]))),
           'lastFiveSecondsRmsDbfs':rounded(db(rms(samples[-5*rate:]))),
           'segments15Seconds':by_segment, 'last12SecondsBySecond':tail,
           'lastToFirstSampleDifference':rounded(np.max(np.abs(samples[-1]-samples[0]))),
           **spectrum(samples,rate)}
    row['sourceUnchanged'] = hashlib.sha256(path.read_bytes()).hexdigest() == before_hash
    # Short low-bitrate excerpts for tool-supported audition only. Never imported into Unity.
    for label, start in [('early',20), ('middle',duration/2-4), ('ending',duration-12)]:
        target = destination / f'{name}_{label}_review.mp3'
        run(['-y', '-ss', str(start), '-i', str(path), '-t', '8', '-vn', '-ac', '1', '-ar', '16000', '-c:a', 'libmp3lame', '-b:a', '16k', str(target)])
    return row

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--output', default=str(ROOT/'Reports/AudioReview_20261021'))
    options = parser.parse_args()
    destination = Path(options.output)
    destination.mkdir(parents=True, exist_ok=True)
    report = {'date':'2026-10-21', 'method':'FFmpeg input loudness statistics and 22.05kHz stereo PCM analysis. No input normalization or source rewrite.',
              'limits':['Signal analysis does not identify instruments, lyrics, cultural authenticity or emotional quality.',
                        'A faded or quiet ending is a loop risk, not proof of a musically valid alternative cut point.',
                        'Frequency-band energy is not a measurement of actual in-game masking.',
                        'Tempo candidates are estimates and may be half/double the musical tempo.'], 'tracks':[]}
    for name,path in SOURCES:
        row=analyse(name,path,destination)
        report['tracks'].append(row)
        print(json.dumps({k:row[k] for k in ['theme','durationSeconds','integratedLufs','truePeakDbtp','loudnessRangeLu','trailingBelowMinus45DbfsSeconds','tempoCandidates','sourceUnchanged']},ensure_ascii=False), flush=True)
    (destination/'Measurements.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print('Report: '+str(destination/'Measurements.json'),flush=True)

if __name__=='__main__':
    main()
