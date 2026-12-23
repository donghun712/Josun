"""Reproducible CC0 foley sound-design pass. No gameplay random state or BGM edits."""
from pathlib import Path
import hashlib
import json
import subprocess
import sys
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
FFMPEG = ROOT / 'Tools/AudioReviewDependencies/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe'
OUT = ROOT / 'Assets/_Project/Resources/PrototypeAudio/Quality'
REPORT = ROOT / 'Reports/QualityPass_20261103/Audio'
RATE = 44100
manifest = []

def locate(name):
    matches = list((ROOT / 'SourceArt/Audio').rglob(name))
    if len(matches) != 1:
        raise ValueError((name, matches))
    return matches[0]

def decode(name, speed=1, lowpass=None, highpass=None):
    src = locate(name)
    filters = [f'asetrate={RATE * speed:.3f}', f'aresample={RATE}']
    if lowpass: filters.append(f'lowpass=f={lowpass}')
    if highpass: filters.append(f'highpass=f={highpass}')
    data = subprocess.check_output([str(FFMPEG), '-v', 'error', '-i', str(src), '-ar', str(RATE),
        '-ac', '1', '-af', ','.join(filters), '-f', 'f32le', '-'])
    x = np.frombuffer(data, np.float32).astype(np.float64)
    nz = np.flatnonzero(np.abs(x) > .001)
    if len(nz): x = x[max(0, nz[0] - 160): min(len(x), nz[-1] + 1000)]
    if len(x): x /= max(.05, np.max(np.abs(x)))
    return x, str(src.relative_to(ROOT))

def save(name, layers, duration=None, peak=.74, loop=False):
    size = max(int(delay * RATE) + len(x) for x, gain, delay, src in layers)
    if duration: size = int(duration * RATE)
    y = np.zeros(size)
    for x, gain, delay, src in layers:
        first = int(delay * RATE); n = min(len(x), size - first)
        if n > 0: y[first:first+n] += x[:n] * gain
    y -= np.mean(y)
    if loop:
        # End overlaps start with complementary weights. Equal samples at the seam.
        fade = min(int(.6 * RATE), size // 4)
        ramp = np.linspace(0, 1, fade)
        y[:fade] = y[-fade:] * (1-ramp) + y[:fade] * ramp
        y = y[:-fade]
        y[-64:] = np.linspace(y[-64], y[0], 64)
    else:
        n = min(200, size // 4); y[:n] *= np.linspace(0, 1, n)
        n = min(int(.04 * RATE), size // 3); y[-n:] *= np.linspace(1, 0, n)
    y = np.tanh(y * .8)
    y *= peak / max(np.max(np.abs(y)), 1e-9)
    pcm = np.round(y * 32767).astype('<i2')
    path = OUT / (name + '.wav')
    with wave.open(str(path), 'wb') as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE); f.writeframes(pcm.tobytes())
    manifest.append(dict(name=name, seconds=round(len(y)/RATE, 4), peak=round(float(np.max(np.abs(y))), 6),
        rmsDb=round(float(20*np.log10(np.sqrt(np.mean(y*y))+1e-12)), 2),
        seamDelta=round(float(abs(y[-1]-y[0])), 8), loop=loop,
        sources=sorted(set(layer[3] for layer in layers)), sha256=hashlib.sha256(path.read_bytes()).hexdigest()))

def layer(name, gain=1, delay=0, speed=1, low=None, high=None):
    x, src = decode(name, speed, low, high)
    return x, gain, delay, src

def make_impacts():
    for v in range(2):
        metal = f'impactMetal_light_00{v}.ogg'
        wood = f'impactWood_light_00{v}.ogg'
        body = 'impactGeneric_light_000.ogg'
        recipes = {
            'SwordImpact': (.18, [(metal, .76, 0, 1.13), (body, .54, .007, 1.05)]),
            'SpearImpact': (.15, [(metal, .48, 0, 1.52), (wood, .68, .003, 1.35)]),
            'ArrowImpact': (.14, [(wood, .85, 0, 1.32), (body, .26, .005, 1.6)]),
            'MatchlockImpact': (.18, [(body, .82, 0, .9), (metal, .29, .010, 1.45)]),
            'PlayerArrowHit': (.21, [(wood, .74, 0, 1.05), ('cloth3.ogg', .41, .008, 1.28),
                                   (body, .48, .010, .78)]),
            'ColdDamage': (.27, [(f'footstep_snow_00{v}.ogg', .7, 0, 1.30, 5400),
                                ('cloth2.ogg', .24, .012, .90, 2300)]),
        }
        for cue, (duration, recipe) in recipes.items():
            save(f'{cue}_{v}', [layer(*p) for p in recipe], duration=duration, peak=.67)

def make():
    OUT.mkdir(parents=True, exist_ok=True); REPORT.mkdir(parents=True, exist_ok=True)
    # Distinct material transients, short tails, restrained dynamics. Cannon/explosion
    # layers are designed from impacts/fire; these are not historical weapon recordings.
    for v in range(2):
        metal = f'impactMetal_light_00{v}.ogg'
        wood = f'impactWood_medium_00{v}.ogg'
        plate = f'impactPlate_heavy_00{v}.ogg'
        recipes = {
            'Sword': [('knifeSlice2.ogg' if v else 'knifeSlice.ogg', 1, 0, .94+v*.06), (metal, .22, .025, 1.15)],
            'Spear': [('cloth2.ogg', .45, 0, 1.35), ('blade_03.ogg', .70, .01, 1.12+v*.05), (wood, .22, .045, 1.2)],
            'Bow': [('cloth1.ogg', .22, 0, 1.5), (wood, .65, .012, 1.8+v*.1), ('knifeSlice.ogg', .28, .025, 1.65)],
            'Matchlock': [(plate, .65, 0, 1.2+v*.08), ('spell_fire_03.ogg', .7, .015, 1.5)],
            'Wisp': [('spell_01.ogg', .6, 0, 1.2+v*.07), ('cloth3.ogg', .3, .02, 1.6)],
            'Fire': [('spell_fire_02.ogg', 1, 0, .92+v*.07)],
            'Throw': [('cloth4.ogg', .75, 0, 1.4), ('knifeSlice.ogg', .35, .02, .85+v*.08)],
            'Explosion': [(plate, .5, 0, .6+v*.04), ('spell_fire_06.ogg', 1, .025, .85+v*.05), ('stones_01.ogg', .35, .08, .8)],
            'Aura': [('spell_02.ogg', .6, 0, .8+v*.06)],
            'ShieldBreak': [(metal, .7, 0, .85), (wood, .5, .025, .8+v*.07)],
            'ShieldReady': [('impactBell_heavy_000.ogg', .7, 0, 1.6+v*.08), ('cloth1.ogg', .2, 0, 1.2)],
            'Cannon': [(plate, .7, 0, .44+v*.03), ('spell_fire_04.ogg', .8, .018, .65), ('impactWood_heavy_000.ogg', .45, .06, .65)],
            'Volley': [('cloth1.ogg', .3, 0, 1.5), (wood, .5, 0, 1.8), (wood, .3, .045, 1.9), ('knifeSlice.ogg', .35, .025, 1.7)],
            'WoodImpact': [(wood, 1, 0, .8+v*.08), ('wood_02.ogg', .3, .02, .85)],
            'Splash': [('Sea.flac', 1, 0, 1.5+v*.1)],
            'EnemyHit': [(metal, .4, 0, 1.15), ('cloth2.ogg', .65, .005, 1.5+v*.06)],
            'EnemyDefeat': [('cloth4.ogg', .65, 0, .9), (wood, .35, .03, .7+v*.04)],
            'PlayerHit': [('cloth3.ogg', .65, 0, .8), ('impactGeneric_light_000.ogg', .65, .01, .7+v*.05)],
            'Experience': [('item_gem_01.ogg', .7, 0, 1.4+v*.06)],
            'Pickup': [('item_coins_01.ogg', .8, 0, 1.15+v*.08)],
            'Chest': [('metalLatch.ogg', .6, 0, 1), ('item_coins_02.ogg', .6, .12, 1.1+v*.06)],
            'Evolution': [('impactBell_heavy_000.ogg', .65, 0, 1.1), ('spell_01.ogg', .55, .10, 1.1+v*.06)],
            'MiniBoss': [('impactWood_heavy_000.ogg', .7, 0, .6), ('impactBell_heavy_000.ogg', .7, .12, .7+v*.03)],
            'MainBoss': [('impactPlate_heavy_000.ogg', .65, 0, .5), ('impactBell_heavy_000.ogg', .7, .18, .58+v*.03)],
            'Clear': [('impactBell_heavy_000.ogg', .65, 0, 1.2), ('confirmation_001.ogg', .65, .18, 1.1+v*.04)],
            'Failure': [('impactBell_heavy_000.ogg', .65, 0, .6), ('cloth4.ogg', .3, .12, .8+v*.04)],
        }
        long = {'Cannon': .82, 'Explosion': .85, 'Evolution': 1.2, 'Chest': .75,
            'Clear': 1.2, 'Failure': 1.1, 'MiniBoss': 1.05, 'MainBoss': 1.3, 'Splash': .5}
        for cue, recipe in recipes.items():
            save(f'{cue}_{v}', [layer(*p) for p in recipe], duration=long.get(cue, .32 if cue not in ('Aura','Fire','Wisp') else .55))
    make_impacts()
    for surface in ('grass', 'snow', 'wood', 'concrete'):
        for v in range(3):
            save(f'Step_{surface}_{v}', [layer(f'footstep_{surface}_00{v}.ogg')], duration=.26, peak=.52)
    for v in range(3):
        save(f'Hoof_{v}', [layer(f'impactWood_light_00{v}.ogg', .7, 0, .78),
            layer(f'footstep_grass_00{v}.ogg', .4, .015, .8)], duration=.28, peak=.60)
    for theme, src, speed, low in [('Wind','Wind.wav',1,2200),('Sea','Sea.flac',1,5000),('Rain','Sea.flac',1.8,7500),('Fire','spell_fire_02.ogg',.8,4500)]:
        x, origin = decode(src, speed, low)
        length = RATE * (16 if theme != 'Fire' else 8)
        # Tile with .3s overlap rather than a hard splice for short source recordings.
        overlap = min(int(.3*RATE), len(x)//4); y = x.copy()
        while len(y) < length + RATE:
            n = min(overlap,len(y),len(x)); t = np.linspace(0,1,n)
            y = np.concatenate((y[:-n], y[-n:]*(1-t)+x[:n]*t, x[n:]))
        save('Ambient_'+theme, [(y[:length],1,0,origin)], peak=.46, loop=True)
    for entry in manifest:
        if entry['peak'] > .80 or entry['seconds'] <= .05: raise AssertionError(entry)
        if entry['loop'] and entry['seamDelta'] > .0001: raise AssertionError(entry)
    (REPORT/'AudioManifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2),encoding='utf-8')
    credits = {'license':'CC0 1.0','processing':'Layered, resampled, filtered, faded, peak-limited mono 44.1kHz 16-bit. Designed effects, not authentic historical recordings.',
        'sources':[{'author':'Kenney','pages':['https://kenney.nl/assets/rpg-audio','https://kenney.nl/assets/impact-sounds','https://kenney.nl/assets/interface-sounds']},
        {'author':'rubberduck','pages':['https://opengameart.org/content/80-cc0-rpg-sfx']},
        {'author':'transitking (submitted by qubodup)','pages':['https://opengameart.org/content/water-waves']},
        {'author':'Luke.RUSTLTD','pages':['https://opengameart.org/content/wind1']}]}
    (OUT/'Credits.json').write_text(json.dumps(credits,ensure_ascii=False,indent=2),encoding='utf-8')
    (REPORT/'Credits.json').write_text(json.dumps(credits,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'clips':len(manifest),'totalSeconds':round(sum(x['seconds'] for x in manifest),2),'directory':str(OUT)}))

if __name__ == '__main__':
    if '--impacts-only' in sys.argv:
        make_impacts()
    else:
        make()
