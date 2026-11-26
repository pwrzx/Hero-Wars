"""Render the original 32-bar 6/8 score. Requires NumPy and SciPy."""
from pathlib import Path

import numpy as np
from scipy import signal
from scipy.io import wavfile


RATE = 44100
EIGHTH = 1 / 3
LENGTH = 64 * RATE
TAU = 2 * np.pi
OUT = Path(__file__).resolve().parents[2] / "Assets/_Game/Resources/Music/KeepAtDawn.wav"


def render():
    rng = np.random.default_rng(412)
    mix = np.zeros((LENGTH, 2))

    def place(voice, seconds, pan, gain):
        # Wrap releases, including the last upbeat, onto the start of the loop.
        start = round(seconds * RATE) % LENGTH
        stereo = voice[:, None] * (gain * np.sqrt([(1 - pan) / 2, (1 + pan) / 2]))
        first = min(len(voice), LENGTH - start)
        mix[start:start + first] += stereo[:first]
        mix[:len(voice) - first] += stereo[first:]

    def noise(t, low, high):
        filt = signal.butter(2, [low, high], btype="bandpass", fs=RATE, output="sos")
        return signal.sosfilt(filt, rng.standard_normal(len(t)))

    def lute(note, when, gain, pan, duration=1.65):
        t = np.arange(round(duration * RATE)) / RATE
        hz = 440 * 2 ** ((note - 69) / 12)
        pick = rng.uniform(.15, .22)
        voice = np.zeros(len(t))
        for h in range(1, min(20, int(15400 / hz)) + 1):
            phase = TAU * hz * h * (1 + .000021 * h**2) * t
            course = np.sin(phase) + .62 * np.sin(phase * 1.0009 + .12)
            weight = np.sin(np.pi * h * pick) / (h**1.25)
            voice += course * weight * np.exp(-t * (2.75 + .54*h))
        voice += .035 * noise(t, 1200, 5900) * np.exp(-t*115)
        env = np.minimum(1, t/.004) * np.minimum(1, (duration-t)/.12)
        place(voice * env, when, pan, gain)

    def sustained(note, when, duration, recorder, gain):
        release = .115 if recorder else .22
        t = np.arange(round((duration + release)*RATE)) / RATE
        hz = 440 * 2 ** ((note-69)/12)
        vibrato = np.minimum(1, t/.46) * np.sin(TAU*rng.uniform(4.4, 5.1)*t)
        drift = .0012*np.sin(TAU*.91*t + rng.uniform(0,TAU))
        freq = hz * (1 + drift + vibrato*(.0017 if recorder else .003) - .004*np.exp(-t*31))
        phase = TAU*np.cumsum(freq)/RATE
        attack = .052 if recorder else .16
        envelope = np.sin(np.minimum(1,t/attack)*np.pi/2)**2
        envelope *= np.cos(np.clip((t-duration)/release,0,1)*np.pi/2)**2
        if recorder:
            voice = np.sin(phase) + .14*np.sin(2*phase) + .20*np.sin(3*phase) + .042*np.sin(5*phase)
            voice += noise(t,1400,5500)*(.055+.11*np.exp(-t*25))
        else:
            voice = np.zeros(len(t))
            for h in range(1, 16):
                partial = h*hz
                body = .43 + np.exp(-((partial-510)/180)**2) + .50*np.exp(-((partial-1090)/270)**2)
                voice += body*np.sin(h*phase+.25*h)*np.exp(-h/14)/h
            voice += .040*noise(t,650,3800)
        place(voice*envelope*(.94+.06*np.sin(TAU*.72*t)), when, .15 if recorder else .32, gain)

    def drum(when, gain, rim=False):
        t = np.arange(RATE//2)/RATE
        if rim:
            hit = .48*np.sin(TAU*210*t)*np.exp(-t*32) + .8*noise(t,750,4800)*np.exp(-t*37)
        else:
            hit = np.sin(TAU*(79*t+.65*(1-np.exp(-t*29))))*np.exp(-t*13)
            hit += .33*np.sin(TAU*139*t)*np.exp(-t*22) + .22*noise(t,350,2700)*np.exp(-t*31)
        place(hit*np.minimum(1,t/.003)*np.minimum(1,(.5-t)/.024), when, -.10, gain)

    # D Dorian. Root, fifth and upper chord tones for each changing lute voicing.
    chords = {
        "d": (38,45,57,62,65), "c": (36,43,55,60,64), "g": (43,50,59,62,67),
        "f": (41,48,57,60,65), "a": (45,52,57,60,64), "e": (40,47,55,59,64),
    }
    harmony = "d d c g f c a d   d f c g e a c d   f c g d f g e a   d c g f g a c d".split()
    # Recorder phrases in eighth-note units; each entry is (onset, pitch, held length).
    melody = [
        [], [], [(3,67,1),(4,69,1.8)], [(0,71,2.7),(3,69,.9),(4,67,1.7)],
        [(0,65,2),(2,64,.8),(3,62,2.4)], [(0,64,3.9),(4,67,1.7)],
        [(0,69,2.8),(3,64,1.8)], [(0,62,3.6)],
        [(1,62,.9),(2,65,.9),(3,69,2.8)], [(0,72,1.8),(2,69,.9),(3,65,2.5)],
        [(0,67,2),(2,64,.8),(3,67,1),(4,69,1.8)], [(0,71,4.2)],
        [(1,67,.9),(2,71,.9),(3,76,1.8),(5,74,.85)], [(0,72,2.9),(3,69,2.3)],
        [(0,67,1.9),(2,64,.9),(3,62,2.6)], [(0,62,3.3)],
        [], [(3,76,1),(4,74,1.8)], [(0,71,2.8),(3,67,2.5)], [(0,69,4.2)],
        [(0,72,1.8),(2,69,.9),(3,65,2.5)], [(1,67,.8),(2,69,.9),(3,71,2.7)],
        [(0,74,2.8),(3,71,1.8)], [(0,69,3.4)],
        [(1,62,.9),(2,65,.9),(3,69,2.7)], [(0,67,1.8),(2,64,.9),(3,60,2.5)],
        [(0,62,1.8),(2,67,.9),(3,71,2.5)], [(0,69,2.8),(3,65,2.6)],
        [(0,67,1.8),(2,69,.9),(3,71,2.8)], [(0,72,2.6),(3,69,2)],
        [(0,67,1.8),(2,64,.9),(3,62,2.7)], [(0,62,3.4)],
    ]
    picking = [
        [(0,0),(.98,2),(2,3),(3,1),(4.04,4),(5,3)],
        [(0,0),(1.48,3),(2,4),(3,1),(4,2),(5.48,3)],
        [(0,0),(1,3),(2.51,2),(3,1),(4.02,4)],
        [(0,0),(1.98,2),(3,1),(3.98,3),(5,2)],
    ]
    for bar, chord in enumerate(harmony):
        start = 2*bar
        notes = chords[chord]
        for beat, idx in picking[bar%4]:
            gain = (.33 if beat==0 else .25 if beat==3 else .18)*rng.uniform(.88,1.06)
            lute(notes[idx], start+beat*EIGHTH+rng.uniform(-.009,.009), gain, -.31)
        if bar%4==3:
            lute(notes[3]+12,start+5.5*EIGHTH,.075,.47)
        for beat,note,length in melody[bar]:
            sustained(note,start+beat*EIGHTH+.018,length*EIGHTH,True,.138)
        if 4<=bar<30:
            bass = notes[0]+12
            sustained(bass,start+.022,1.76 if bar%4!=2 else .91,False,.205)
            if bar%4==2:
                sustained(notes[1]+12,start+1.09,.69,False,.135)
        if 8<=bar<30:
            drum(start+.012,.19 if bar<24 else .15)
            drum(start+1.019,.105,True)
            if bar%4==2: drum(start+5*EIGHTH,.065,True)

    # Circular room reflections keep the room tone continuous at the loop point.
    dry=mix.copy()
    for channel in range(2):
        impulse=np.zeros(round(.99*RATE))
        for ms,level in [(23,.13),(41,.10),(73,.075),(109,.055)]:
            impulse[round((ms+channel*7)*RATE/1000)]=level
        times=np.arange(len(impulse))/RATE
        impulse+=rng.normal(0,.005,len(times))*np.exp(-times*6)*np.minimum(1,times/.07)
        impulse=signal.sosfilt(signal.butter(2,4400,fs=RATE,output="sos"),impulse)
        tail=signal.fftconvolve(.68*dry[:,channel]+.32*dry[:,1-channel],impulse)
        mix[:,channel]+=tail[:LENGTH]
        mix[:len(tail)-LENGTH,channel]+=tail[LENGTH:]
    mix *= .83 / np.max(np.abs(mix))
    OUT.parent.mkdir(parents=True,exist_ok=True)
    wavfile.write(OUT,RATE,np.int16(np.round(mix*32767)))


if __name__ == "__main__":
    render()
