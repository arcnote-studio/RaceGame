"""Flight themes, in Track.Courses order. Original instrumental scores, no samples.

Each line is one bar. Chord, then melody in sixteenths (default 2, '-' rests).
Sections are the hook, answer and turnaround. See FlightMusic.arrange for the
instrumental break, the harmonised return and the pickup into the next loop.
"""
from dataclasses import dataclass


@dataclass(frozen=True)
class Theme:
    name: str
    bpm: int
    groove: str
    lead: str
    reply: str
    bars: str


THEMES = (
    # SKYLINE. A major. An upbeat jumps a fourth, then the answer falls in steps.
    Theme("Updraft", 154, "sky", "stack", "keys", """
Dmaj7  - E5 A5:5 G#5:1 F#5:4 E5
E      B4:3 C#5:1 E5:4 F#5:3 E5:1 C#5 B4
C#m7   - E5 G#5:5 F#5:1 E5:4 C#5
F#m7   A4:3 B4:1 C#5:6 - A4 C#5
Dmaj7  - E5 A5:5 G#5:1 F#5:4 E5
E      B4:3 C#5:1 E5:4 B5:3 A5:1 G#5 E5
A      F#5:3 E5:1 C#5:4 B4:3 C#5:1 E5 A4
A7     G4:4 A4:6 - C#5 E5

Bm7    F#5:6 E5 D5:3 C#5:1 B4 D5
E      G#4:4 B4:3 C#5:1 B4:4 - B4
C#m7   C#5:6 B4 G#4:3 A4:1 B4 E5
F#m7   C#5:8 - C#5 B4 A4
Bm7    D5:3 C#5:1 B4:4 F#4:3 A4:1 B4 D5
C#m7   E5:3 D5:1 C#5:4 G#4:3 B4:1 C#5 E5
Dmaj7  F#5:4 E5 D5 C#5:4 B4 A4
E      B4:5 -:1 G#4 B4:3 C#5:1 E5 F#5

F#m7   A5:6 G#5 F#5:4 C#5 E5
Dmaj7  F#5:6 E5 D5:4 - D5
A      C#5:3 B4:1 A4:4 C#5 E5 A5:4
E      G#5:6 E5 B4:4 C#5 E5
Bm7    D5:3 F#5:1 A5:6 F#5 E5 D5
C#m7   E5:3 G#5:1 B5:6 G#5 F#5 E5
Dmaj7  A5:6 F#5 E5:4 D5 C#5
E      B4:4 E5:6 -:6
"""),
    # SUNSPIRE. C major. Repeated calls climb from the horns to the top voice.
    Theme("Daybreak", 160, "summit", "horn", "stack", """
C      G4 G4 C5:4 E5:3 D5:1 C5 E5
G      D5:6 B4 G4:4 - G4
Am7    A4 A4 C5:4 E5:3 D5:1 C5 E5
Fmaj7  F5:6 E5 C5:4 - C5
Dm7    D5 D5 F5:4 A5:3 G5:1 F5 D5
Em7    E5 E5 G5:4 B5:3 A5:1 G5 E5
F      A5:4 G5:3 F5:1 E5:4 D5 C5
G      D5:6 G4 B4:4 -:4

Am7    - C5 E5:3 G5:1 A5:4 G5 E5
Em7    B4:3 C5:1 D5:8 - B4
F      - A4 C5:3 E5:1 F5:4 E5 C5
C      G4:3 A4:1 G4:8 - G4
Dm7    A4:3 C5:1 D5 D5 F5:4 - D5
Am7    E5:3 C5:1 A4 A4 C5:4 - C5
Bb     D5:3 F5:1 Bb5:4 A5:3 G5:1 F5 D5
G      G5:8 D5:4 -:4

Fmaj7  C5 A4 C5:4 E5:4 F5:4
G      D5 B4 D5:4 F5:4 G5:4
Em7    E5 B4 E5:4 G5:4 B5:4
Am7    A5:10 - G5 E5
Dm7    F5:6 D5 A4:4 C5 D5
Em7    G5:6 E5 B4:4 D5 E5
F      A5:4 G5:4 F5:3 G5:1 A5 C6
G      B5:4 G5:4 D5:4 -:4
"""),
    # POLAR ARC. F minor. Displaced ice chimes cut across a two-step break.
    Theme("Iceblink", 174, "ice", "prism", "reed", """
Fm9    C5:3 Ab5:1 - G5:3 F5:1 - C5 Eb5
Dbmaj7 F5:3 Ab5:1 - G5:3 F5:1 - Eb5 C5
Ab     Eb5:3 C5:1 - Ab4:3 C5:1 - Eb5 G5
Eb     Bb4:6 G4 Bb4:3 C5:1 Eb5 -
Fm9    C5:3 Ab5:1 - G5:3 F5:1 - C5 Eb5
Dbmaj7 F5:3 C6:1 - Bb5:3 Ab5:1 - G5 F5
Bbm7   Db5:4 F5:3 Eb5:1 Db5:4 C5 Bb4
C7     G4 Bb4 C5:5 -:1 G4 Bb4 E5

Dbmaj7 Ab5:8 F5:3 Eb5:1 F5 Ab5
Eb     G5:6 Eb5 Bb4:4 - Eb5
Cm7    G5:8 Eb5:3 D5:1 C5 G4
Fm7    Ab4:4 C5:6 - C5 Eb5
Bbm7   F5:6 Db5 Bb4:4 C5 Db5
Cm7    G5:6 Eb5 C5:4 D5 Eb5
Dbmaj7 F5:3 C6:1 - Bb5:3 Ab5:1 - G5 F5
C7     E5:6 C5 G4:4 -:4

Fm     F5 C5 - Ab4 F4:4 Ab4 C5
Eb     G5 Eb5 - Bb4 G4:4 Bb4 Eb5
Db     Ab5 F5 - Db5 Ab4:4 Db5 F5
C7     G5:6 E5 C5:4 - C5
Bbm7   Db5:3 F5:1 Ab5 F5 Db5:4 C5 Bb4
Dbmaj7 C5:3 F5:1 Ab5 C6 Ab5:4 G5 F5
C7     E5:3 C5:1 G4 Bb4 C5:4 E5 G5
C7     Bb5:3 G5:1 E5:4 C5:4 -:4
"""),
    # NEON BAY. G minor, Dorian colour on C9. Off-beat pairings leave room for the bass.
    Theme("NightShift", 144, "city", "reed", "keys", """
Gm9    -:3 D5:1 F5 G5:3 -:1 Bb5:1 A5:1 G5 D5
C9     - E5:3 -:1 D5 C5:3 Bb4:1 G4 -
Fmaj7  -:3 C5:1 E5 G5:3 -:1 A5:1 G5:1 E5 C5
Bbmaj7 - D5:3 -:1 C5 A4:3 G4:1 F4 -
Am7    -:3 A4:1 C5 E5:3 -:1 G5:1 E5:1 C5 A4
D7     - D5:3 -:1 C5 A4:3 F#4:1 D4 -
Gm7    G4:3 Bb4:1 D5 G5 G4:3 Bb4:1 C5 D5
D7     F#5:3 -:1 E5:1 D5:1 C5 A4:4 -:4

Ebmaj7 G5:5 F5:1 Eb5 D5:4 C5 Bb4
F      A4:3 C5:1 F5:6 - C5 F5
Dm7    A5:5 G5:1 F5 E5:4 D5 C5
Gm9    Bb4:3 D5:1 G5:6 - D5 G5
Cm7    Eb5:3 G5:1 Bb5:4 G5:3 Eb5:1 D5 C5
F      A4:3 C5:1 F5:4 E5:3 D5:1 C5 A4
Bbmaj7 Bb4:4 D5:3 F5:1 A5:4 G5 F5
D7     F#5:4 A5:4 C6:3 A5:1 F#5 D5

Gm7    D5:1 F5:1 G5 - D5 G5:6 -
Gm7    C5:1 D5:1 F5 - C5 D5:6 -
C9     C5:1 E5:1 G5 - C5 Bb5:3 A5:1 G5 E5
C9     D5:3 C5:1 Bb4 G4 E4:4 G4 Bb4
Ebmaj7 G4:3 Bb4:1 D5 F5 G5:6 -
Dm7    F4:3 A4:1 C5 E5 F5:6 -
Cm7    Eb5 D5 C5 Bb4 G4:3 Bb4:1 C5 Eb5
D7     D5:6 A4 C5 F#4 -:4
"""),
    # JADE RIFT. E minor. Bent notes, octave guitar responses and a low tom line.
    Theme("Cascade", 166, "rock", "guitar", "flute", """
Em     E5:4 - B4 D5 E5:4 G5
C      E5:6 D5 C5:4 B4 G4
G      D5:4 - B4 D5 G5:4 A5
D      F#5:6 E5 D5:4 A4 B4
Em     E5:4 - B4 D5 E5:4 G5
C      A5:6 G5 E5:4 D5 C5
Am7    A4 C5 E5 G5 A5:4 G5 E5
B7     D#5:6 B4 F#4:4 -:4

Cmaj7  G4:3 A4:1 B4:4 E5:6 D5
D      F#5:3 E5:1 D5:4 A4:6 B4
Em7    G4:3 A4:1 B4:4 G5:6 F#5
Em7    E5:8 - E5 D5 B4
C      C5:3 D5:1 E5:4 G5:3 A5:1 G5 E5
D      D5:3 E5:1 F#5:4 A5:3 B5:1 A5 F#5
B7     B5:6 A5 F#5:4 D#5 B4
B7     D#5:4 F#5:4 B4:4 -:4

Am     A4 E5 A5:4 G5:3 E5:1 D5 C5
Em     B4 E5 G5:4 F#5:3 E5:1 D5 B4
C      C5 G5 E5:4 D5:3 C5:1 B4 G4
D      A4 D5 F#5:4 A5:6 F#5
Em     E5:4 - B4 D5 E5:4 G5
D      F#5:4 - A4 D5 F#5:4 A5
Cmaj7  B5:6 G5 E5:4 D5 C5
B7     B4:6 D#5 F#5:4 -:4
"""),
    # HELIX. D minor. Each ascent lands higher, followed by the long fall.
    Theme("Apogee", 170, "orbit", "pulse", "horn", """
Dm     D5 F5 A5:3 -:1 A5:3 G5:1 F5 D5
Bb     D5 F5 Bb5:3 -:1 Bb5:3 A5:1 G5 F5
F      F5 A5 C6:3 -:1 C6:3 Bb5:1 A5 F5
C      G5:4 E5:4 C5:6 -
Gm7    Bb4 D5 G5:3 -:1 G5:3 F5:1 D5 Bb4
Dm     A4 D5 F5:3 -:1 F5:3 E5:1 D5 A4
Em7b5  Bb4 D5 G5:4 E5:3 D5:1 Bb4 G4
A7     A4:4 C#5:4 E5:4 G5 A5

Bbmaj7 F5:8 D5:3 F5:1 A5 F5
C      G5:6 E5 C5:4 - E5
Am7    A5:8 G5:3 E5:1 C5 A4
Dm     D5:6 E5 F5:4 - A4
Gm     Bb4:4 D5:3 F5:1 G5:4 F5 D5
F      A4:4 C5:3 E5:1 F5:4 E5 C5
Bb     D5:4 F5:3 A5:1 Bb5:4 A5 F5
A7     E5:3 C#5:1 A4:4 E5:4 -:4

Dm     A4:3 D5:1 F5 A5 D5:3 F5:1 A5 D6
C      C6:4 G5:4 E5:4 C5:4
Bb     F4:3 Bb4:1 D5 F5 Bb4:3 D5:1 F5 Bb5
Am7    A5:4 E5:4 C5:4 A4:4
Gm     G4 Bb4 D5:4 G5:4 F5 D5
Bb     Bb4 D5 F5:4 Bb5:4 A5 F5
A7     C#5 E5 A5:4 G5:3 F5:1 E5 C#5
A7     E5:4 C#5:4 A4:4 -:4
"""),
    # TIDAL RUN. G major. The pan's syncopation is answered by short piano chords.
    Theme("Surfline", 148, "island", "pan", "reed", """
Gmaj7  B4:3 D5:3 G5:4 F#5 D5 B4
D      A4:3 D5:3 F#5:4 E5 D5 -
Em7    B4:3 D5:3 G5:4 F#5 E5 D5
Cmaj7  G4:3 A4:1 B4 C5 E5:6 -
Am7    A4:3 C5:3 E5:4 G5 E5 C5
D7     A4:3 C5:3 F#5:4 A5 F#5 D5
G      G5:6 D5 B4:3 A4:1 G4 B4
D7     A4:4 D5:6 - D5 A4

Cmaj7  E5:4 - D5 C5:3 E5:1 G5 A5
Bm7    F#5:4 - D5 B4:3 D5:1 F#5 G5
Am7    E5:4 - C5 A4:3 B4:1 C5 E5
Gmaj7  D5:3 B4:1 G4:6 - G4 A4
Cmaj7  B4:3 C5:1 E5 G5 B5:4 A5 G5
Bm7    F#5:3 D5:1 B4 D5 A5:4 G5 F#5
Am7    E5:3 C5:1 A4 C5 G5:4 E5 C5
D7     D5:4 A4:4 F#4:4 -:4

Em7    G5:4 E5 D5 B4:4 - B4
A7     C#5:3 E5:3 A5:6 -:4
Am7    G5:4 E5 C5 A4:4 - A4
D      D5:3 F#5:3 A5:6 -:4
Bm7    B5:4 F#5 D5 B4:3 D5:1 F#5 A5
Em7    G5:4 E5 D5 B4:3 D5:1 E5 G5
Cmaj7  E5:4 C5 G4 B4:3 C5:1 D5 E5
D7     F#5:4 A5:4 D5:4 -:4
"""),
    # ECHO CAVE. C# minor. The spaces between the strikes hold the stereo echoes.
    Theme("Geode", 158, "cave", "crystal", "flute", """
C#m    G#4 C#5 E5:3 -:3 E5 D#5 C#5
Amaj7  E5:4 -:4 A4 C#5 E5 G#5
F#m7   A5:3 G#5:1 F#5:3 -:3 E5 C#5 A4
G#7    D#5:4 -:4 B#4 D#5 F#5 D#5
C#m    G#4 C#5 E5:3 -:3 E5 D#5 C#5
Amaj7  G#5:4 -:4 A4 C#5 E5 G#5
F#m7   A5 G#5 F#5:4 E5 C#5 A4:4
G#7    G#4:4 B#4:4 D#5:4 -:4

Amaj7  C#5:6 E5 G#5:6 E5
B      F#5:4 - D#5 B4:6 D#5
G#m7   B4:6 D#5 F#5:6 D#5
C#m    E5:4 - C#5 G#4:6 B4
F#m7   C#5:3 E5:1 F#5:6 - E5 C#5
A      A4:3 C#5:1 E5:6 - C#5 A4
D      D5:3 F#5:1 A5:6 - F#5 D5
G#7    D#5:6 B#4 G#4:4 -:4

Amaj7  A4 C#5 E5:3 -:3 E5 F#5 G#5
G#m    B4 D#5 F#5:3 -:3 F#5 G#5 B5
F#m7   A5:3 G#5:1 F#5 E5 C#5:4 - C#5
C#m    E5:8 G#4 B4 C#5 E5
D      A5:3 F#5:1 D5:6 - F#5 A5
A      G#5:3 E5:1 C#5:6 - E5 G#5
F#m7   F#5:3 E5:1 C#5:4 A4:3 G#4:1 F#4 A4
G#7    G#4:4 D#5:4 B#4:4 -:4
"""),
    # ABYSS. B minor. A floating, legato top line over fast, skipping drums.
    Theme("Undertow", 162, "deep", "tide", "prism", """
Gmaj7  D5:6 B4 F#5:6 E5
A      C#5:6 A4 E5:4 F#5 E5
Bm9    D5:6 B4 C#5:3 D5:1 F#5 A5
Bm9    F#5:10 - D5 C#5
Gmaj7  D5:6 B4 F#5:6 E5
A      C#5:6 A4 E5:4 F#5 G5
Dmaj7  A5:6 F#5 E5:3 F#5:1 D5 A4
F#7    C#5:8 A#4:4 -:4

Em9    - B4 G5:4 F#5 G5 B5:4
A      A5:3 G5:1 E5:6 - E5 C#5
F#m7   - A4 F#5:4 E5 F#5 A5:4
Bm7    F#5:3 E5:1 D5:6 - D5 B4
Em9    - B4 E5:4 F#5 G5 B5:4
Gmaj7  A5:3 G5:1 F#5:6 - D5 B4
Cmaj7  E5:6 C5 G4:3 B4:1 C5 E5
F#7    F#5:6 E5 C#5:4 -:4

Bm9    B4 D5 E5:4 F#5:3 E5:1 D5 C#5
A      E5:8 C#5:4 A4:4
Gmaj7  B4 D5 E5:4 G5:3 F#5:1 E5 D5
D      A5:8 F#5:4 E5 D5
Em7    G5:6 F#5 E5:3 D5:1 B4 D5
F#m7   A5:6 G5 F#5:3 E5:1 C#5 E5
Gmaj7  B5:6 A5 G5:4 F#5 D5
F#7    E5:4 C#5:4 A#4:4 -:4
"""),
    # HIGHRISE. Answer the offbeat brass call with a rising glassy phrase.
    Theme("Crosswind", 152, "city", "horn", "prism", """
Dbmaj7  - F5 F5:3 Eb5:1 C5:4 Ab4 C5
Eb      Bb4 Eb5 - Eb5 G5:4 F5 Eb5
Fm7     C5:3 Ab4:1 C5 F5 - Ab5 G5 F5
Ab      Eb5:6 C5:4 - Ab4 Bb4
Dbmaj7  - F5 F5:3 Eb5:1 C5:4 Ab4 C5
Eb      Bb4 Eb5 - Eb5 G5:4 Ab5 G5
Bbm7    F5:3 Db5:1 F5 Bb5 - Ab5 F5 Db5
C7      E5:6 G5 C5:4 -:4

Abmaj7  Eb5:4 C5 Ab4 Bb4 C5:4 G4
Bbm7    F4 Bb4 Db5:4 F5:6 Eb5
Cm7     G5:4 Eb5 C5 D5 Eb5:4 Bb4
Dbmaj7  Ab4 C5 Db5:4 Ab5:6 -
Bbm7    Bb4 Db5:4 C5 F5 Db5:4 C5
Eb9     Bb4 Eb5:4 Db5 G5 F5:4 Eb5
Abmaj7  C5:4 Eb5 G5 - Ab5 G5 Eb5
C7      E5:4 C5:4 Bb4:4 G4:4

Fm7     Ab4 C5 F5:6 C5:4 Ab4
Eb      G4 Bb4 Eb5:6 Bb4:4 G4
Dbmaj7  F4 Ab4 Db5:6 C5:4 Ab4
Cm7     G4 C5 Eb5:4 G5:4 - Eb5
Bbm7    F5:3 Db5:1 Bb4:4 - F5 Eb5 Db5
Cm7     G5:3 Eb5:1 C5:4 - G5 F5 Eb5
Dbmaj7  Ab5:6 G5 F5:4 Eb5 Db5
C7      C5 E5 G5:4 C5:4 -:4
"""),
    # FOUNDRY. Hammering unisons, then long high notes over a rolling bass.
    Theme("Redline", 172, "rock", "guitar", "pulse", """
Em      E4 E4 B4:3 A4:1 G4 E4 D5:4
Cmaj7   C5:3 B4:1 G4:4 E4 G4 B4 C5
D       D5:4 A4 D5 F#5:3 E5:1 D5 A4
B7      B4:6 D#5:4 - F#4 B4
Em      E4 E4 B4:3 A4:1 G4 E4 G5:4
Cmaj7   E5:3 D5:1 C5:4 G4 B4 C5 E5
Am7     A5:4 E5 A5 G5:3 E5:1 C5 A4
B7      F#5:6 D#5 B4:4 -:4

C       G5:6 E5 C5:4 D5 E5
D       F#5:6 D5 A4:4 B4 D5
Em7     E5:4 B4 E5 G5:4 F#5 E5
Bm7     D5:8 B4:4 - F#4
C       G4 C5 G5:6 E5 D5 C5
D       A4 D5 A5:6 F#5 E5 D5
Am7     E5:4 C5 E5 G5:4 A5:4
B7      F#5:4 D#5:4 B4:4 -:4

Em      E5:3 -:1 E5 B4 E5:3 -:1 E5 G5
F       F5:3 -:1 F5 C5 A4:4 C5 F5
Em      E5:3 -:1 E5 B4 E5:3 -:1 E5 D5
D       A4 D5 F#5:4 A5:4 F#5 D5
Cmaj7   C5:4 E5 C5 G4 B4 C5:4
Am7     A4:4 C5 E5 G5 E5 A5:4
F#7     F#5:4 C#5 F#5 E5:4 C#5 A#4
B7      B4 D#5 F#5:4 B4:4 -:4
"""),
    # STARDOCK. E major. Descending three-note echoes over a rising bass.
    Theme("Parallax", 156, "orbit", "stack", "crystal", """
Amaj7  E5:4 B4 C#5:4 E5 G#5 F#5
B      D#5:4 B4 F#5:4 D#5 B4 -
C#m7   - G#4 C#5 E5 G#5:3 F#5:1 E5 C#5
Emaj7  B4:6 G#4:4 - B4 D#5
Amaj7  E5:4 B4 C#5:4 E5 G#5 F#5
B      D#5:4 B4 F#5:4 G#5 A5 F#5
C#m7   G#5:3 F#5:1 E5 C#5 B4 C#5 E5 G#5
G#m7   F#5:6 D#5 B4:4 -:4

F#m9   A4 C#5 E5:4 G#5:6 F#5
B      D#5:3 C#5:1 B4:4 - F#5 D#5 B4
Emaj7  G#4 B4 D#5:4 F#5:6 E5
C#m7   B4:3 C#5:1 E5:4 - G#5 E5 C#5
F#m7   A4 C#5 F#5:4 A5:6 G#5
G#m7   B4 D#5 G#5:4 B5:6 A5
Amaj7  G#5 E5 C#5:4 F#5 E5 C#5:4
B7     D#5:6 C#5 B4:4 -:4

C#m7   C#5:6 - G#5 E5 C#5:4
B      D#5:6 - F#5 D#5 B4:4
Amaj7  E5:6 - A5 E5 C#5:4
E      G#5:4 E5 B4 G#4:4 B4:4
F#m7   - A4 C#5:4 E5 F#5 A5:4
G#m7   - B4 D#5:4 F#5 G#5 B5:4
Amaj7  A5:4 G#5 E5 F#5:4 E5 C#5
B7     D#5 F#5 A5:4 B4:4 -:4
"""),
    # METEOR. F# minor. Two short pickups, a leaping fifth and a clipped reply.
    Theme("Slingshot", 178, "ice", "pulse", "guitar", """
F#m7   C#5:1 C#5:1 F#5:4 E5 C#5:4 - A4
Dmaj7  B4 A4 D5:4 F#5:3 E5:1 D5 A4
A      C#5:1 C#5:1 E5:4 C#5 A4:4 B4 C#5
E      B4:6 G#4 B4:4 -:4
F#m7   C#5:1 C#5:1 F#5:4 E5 C#5:4 - A4
Dmaj7  B4 A4 D5:4 F#5:3 E5:1 D5 F#5
Bm7    A5:4 F#5 D5 B4 D5 F#5:4
C#7    G#5:6 E#5 C#5:4 -:4

Dmaj7  - A4 F#5:6 E5 D5 A4
E      B4 E5 G#5:4 F#5:3 E5:1 B4:4
C#m7   - G#4 E5:6 D5 C#5 G#4
F#m7   A4 C#5 F#5:4 E5:3 C#5:1 A4:4
Dmaj7  F#4 A4 D5 F#5 A5:6 F#5
Bm7    D5 F#5 A5 B5:4 A5 F#5 D5
G#7    D#5:4 G#5 A5 G#5 F#5 D#5:4
C#7    E#5:6 D5 C#5:4 -:4

F#m9   F#5:6 - C#5:4 A4 C#5
A      E5:4 C#5 A4 E5:6 C#5
Bm7    D5:4 F#5 D5 B4:4 D5 F#5
Dmaj7  A5:6 F#5 E5:4 D5:4
Bm7    D5 F#5 A5:4 B5:6 F#5
C#m7   E5 G#5 B5:4 G#5:4 E5 C#5
Dmaj7  F#5:3 E5:1 D5 A4 F#4 A4 D5 F#5
C#7    G#5:4 E#5 C#5 G#4:4 -:4
"""),
    Theme("HeatHaze", 151, "sky", "prism", "guitar", """
G       - G4 B4 D5:4 G4 B4 D5
Em7     G5:4 E5:3 D5:1 E5:4 D5 B4
Cmaj7   D5 E5:4 D5 E5 D5 B4:4
D       A4 G4 -:4 G4 -:4 B4
Bm7     B4 D5 E5 F#5:3 E5:1 D5:3 E5:1 F#5
C       E5:3 G5:1 D5 B4 G5:4 D5 B4
Am7     A4 C5 D5 B4 C5 D5 B4:4
D7      A4:4 G4 - G4 -:4 B4

Bm7     G4 G4 D5 G5 G5 G5 D5 G5
C       E5 E5 G5 D5:6 B4 D5
Am7     D5:4 D5 E5 G5:4 G5 G5
D7      E5:6 E5 D5 B4 A4 B4
G       E5 E5 F#5 G5:4 E5 G5 F#5
Em7     G5:4 G5:3 E5:1 D5:4 B4 D5
Cmaj7   G4 G4:4 B4 A4 G4 A4:4
D       B4 B4 A4:4 - D5:4 -

G       D5 B4 G4 B4:3 G4:1 B4:3 G4:1 B4
Em7     -:3 D5:1 F#5 G5 D5:4 F#5 G5
Cmaj7   E5 D5 D5 B4 D5 D5 B4:4
D       -:4 A4 B4 A4 B4:4 G4
Bm7     G5 D5 E5 B4 E5 D5 E5 B4
C       D5 B4 A4 B4:6 A4 G4
Am7     D5:4 C5 B4 C5:4 B4 A4
D7      G4:6 - G4 - G4 D5

"""),
    Theme("Lagoon", 149, "island", "flute", "pan", """
F       F4 C5 F5:4 C5 F5:4 C5
C       D5 C5 A4 G4:3 A4:1 C5:3 A4:1 G4
Dm7     A4:3 C5:1 F5 F4 C5:4 F5 F4
A#m7    G4 A4 G4 F4 A4 G4 F4:4
F       C5:4 F5 G5 F5 G5:4 F5
Gm7     D5 C5 A4 G4 A4 C5 A4 G4
C7      A4 D5 C5 D5:6 C5 A4
F       F4:4 G4 - G4:4 - F4

F       A4:6 A4 C5 A4 G4 A4
Gm7     G5 G5 F5 D5:4 C5 D5 F5
C7      D5:4 D5:3 C5:1 F5:4 A5 F5
F       F5 F5:4 C5 F5 G5 F5:4
F       G5 G5 F5:4 D5 C5:4 D5
C       A4 A4 C5 D5:3 C5:1 D5:3 C5:1 C5
Dm7     G4:3 G4:1 A4 C5 -:4 C5 A4
A#m7    G4 G4 F4 F4 G4 F4 F4:4

F       C5:4 D5 F5 D5 F5:4 G5
C       A5 F5 C5 A4 C5 F5 C5 A4
Dm7     D5 C5 A4 C5:6 A4 C5
A#m7    A4:4 C5 F5 C5:4 F5 G5
F       G4:6 C5 A4 C5 A4 C5
Gm7     A4 G4 F4 F5:4 G4 F4 F5
C7      C5:4 A4:3 G4:1 A4:4 G4 F4
F       G4 F4:4 - F4 - C5:4

"""),
    Theme("PetalRush", 162, "orbit", "crystal", "prism", """
Dmaj7   E5 F#5 C#5 B4 F#5 C#5 B4:4
E       C#5:4 E5 F#5 E5 F#5:4 E5
A       C#5 B4 A4 C#5 A4 B4 A4 C#5
F#m7    E5 F#5 E5 F#5:6 E5 C#5
D       A5:4 F#5 E5 F#5:4 E5 C#5
A       E5:6 F#5 C#5 F#5 C#5 B4
Bm7     - A4 B4 C#5:4 A4 B4 C#5
E       B4:4 C#5:3 A4:1 C#5:4 A4 B4

D       D5 D5:4 E5 F#5 D5 F#5:4
A       A5 A5 G#5:4 F#5 E5:4 F#5
Bm7     F#5 F#5 E5 C#5:3 A5:1 C#5:3 E5:1 A5
E       G#5:3 G#5:1 F#5 E5 C#5:4 E5 F#5
Dmaj7   F#5 F#5 E5 F#5 A5 F#5 E5:4
E       G#5:4 G#5 A5 F#5 E5:4 F#5
A       D5 D5 E5 C#5 B4 C#5 E5 B4
F#m7    G#5 G#5 A5 F#5:6 E5 F#5

Dmaj7   A4:4 B4 C#5 B4:4 C#5 E5
E       A5:6 F#5 E5 F#5 E5 C#5
A       A5 G#5 F#5 E5:4 G#5 F#5 E5
F#m7    C#5:4 E5:3 F#5:1 E5:4 F#5 E5
D       D5 B4:4 C#5 B4 C#5 B4:4
A       D5 E5 F#5:4 E5 F#5:4 C#5
Bm7     B4 A4 A5 G#5:3 A5:1 A4:3 A5:1 G#5
E       F#5:3 E5:1 - A4 E5:4 - A4

"""),
    Theme("CraneDance", 157, "city", "horn", "guitar", """
Gm7     G4 G4 D5 G4:6 D5 -
Eb      Bb4:4 C5 Bb4 C5:4 Bb4 A4
F       G4:6 D5 D5 D5 D5 -
D7      G5 F5 Bb4 D5:4 F5 Bb4 D5
Gm7     F5:4 G4:3 D5:1 G4:4 D5 D5
Bb      Bb4 G4:4 Bb4 G4 Bb4 -:4
Cm7     A4 G4 C5:4 G4 C5:4 Bb4
D7      A4 F5 D5 -:3 D5:1 F5:3 D5:1 -

Gm7     D5:3 D5:1 Eb5 G5 G5:4 G5 Eb5
Bb      F5 F5 G5 Eb5 D5 Eb5 G5:4
Cm7     D5:4 D5 C5 Bb4 D5:4 Bb4
D7      Bb4 Bb4 Bb4 C5 Eb5 C5 Bb4 Eb5
Gm7     D5 D5 Eb5 D5:6 F5 D5
Eb      G5:4 G5 F5 G5:4 D5 G5
F       C5:6 C5 A4 Bb4 D5 Bb4
D7      G4 G4 D5 -:4 Bb4 - D5

Gm7     G5:4 F5:3 Eb5:1 F5:4 Eb5 D5
Eb      A4 Bb4:4 C5 Bb4 C5 A4:4
F       G4 D5 G4:4 D5 G4:4 D5
D7      Bb4 G4 Bb4 A4:3 Bb4:1 G4:3 Bb4:1 A4
Gm7     C5:3 D5:1 F5 G5 D5:4 F5 G5
Bb      A4 Bb4 C5 D5 Bb4 C5 D5:4
Cm7     G4:4 Bb4 G4 Bb4 G4:4 D5
D7      - A4 - G4 - A4 - G4

"""),
    Theme("Spillway", 165, "deep", "stack", "tide", """
Bbmaj7  D4 A4 D5 F5:4 A4 D5 F5
C       A4:4 C5:3 D5:1 C5:4 D5 D5
Dm7     C5 F5:4 D5 F5 D5 D5:4
F       C5 C5 A4:4 C5 A4:4 F4
Gm7     F4 A4 C5 A4:3 C5:1 A4:3 C5:1 A4
Dm7     D5:3 F5:1 G5 F5 F5:4 G5 F5
Bb      A4 D5 C5 A4 D5 C5 A4:4
A7      A4:4 F4 G4 F4 G4:4 -

Gm7     F5 F5 A5 G5 F5 G5 A5 F5
Dm7     G5 G5 D5 F5:6 D5 F5
Bb      F5:4 F5 A5 C5:4 D5 C5
A7      C5:6 C5 F5 D5 F5 D5
Bbmaj7  D5 D5 C5 F5:4 D5 F5 C5
C       C5:4 C5:3 F5:1 D5:4 F5 D5
Dm7     G5 G5:4 C5 A4 G4 A4:4
F       A4 A4 G4:4 F4 A4:4 F4

Bbmaj7  D4 F5 D5 A4:3 D5:1 F5:3 D5:1 A4
C       C5:3 A4:1 A4 F4 A4:4 A4 F4
Dm7     C5 D5 F5 A4 D5 F5 A4:4
F       D5:4 G5 C5 G5 C5:4 D5
Gm7     F5 G5 A5 G5 A5 G5 A5 G5
Dm7     D5 F5 A4 F5:6 A4 D5
Bb      C5:4 F5 C5 F5:4 C5 D5
A7      A4:6 D5 A4 D5 A4 -

"""),
    Theme("Whiteout", 176, "ice", "prism", "crystal", """
Am7     A5 C5 E5:4 C5 E5:4 F5
F       A4 A5 G5 E5:3 G5:1 A5:3 G5:1 E5
C       C5:3 B4:1 A4 D5 B4:4 A4 D5
G       E5 F5 D5 B4 F5 D5 B4:4
Am7     A5:4 E5 C5 E5 C5:4 E5
Dm7     F5 A5 E5 C5 E5 A5 E5 C5
F       D5 E5 C5 E5:6 C5 E5
E7      E5:4 C5 B4 C5:4 B4 A4

Am7     F5:6 F5 G5 F5 E5 F5
Dm7     C5 C5 E5 G5:4 A5 G5 E5
F       A5:4 A5:3 G5:1 C5:4 E5 C5
E7      F5 F5:4 E5 F5 D5 F5:4
Am7     G5 G5 A5:4 F5 G5:4 F5
F       E5 E5 F5 E5:3 D5:1 E5:3 F5:1 D5
C       C5:3 C5:1 E5 C5 A4:4 C5 E5
G       B4 B4 C5 B4 A4 B4 C5:4

Am7     A4:4 E5 A5 E5 A5:4 E5
F       G5 E5 D5 C5 D5 E5 D5 C5
C       E5 F5 E5 F5:6 E5 D5
G       E5:4 D5 C5 D5:4 C5 B4
Am7     E5:6 F5 G5 F5 G5 A5
Dm7     E5 C5 E5 C5:4 C5 E5 C5
F       D5:4 E5:3 A5:1 E5:4 A5 G5
E7      E5 F5:4 - F5 - A4:4

"""),
    Theme("LanternRun", 168, "city", "bamboo", "silk", """
G       A4 D5 G5 A5 D5 G5 A5:4
Em7     G5:4 E5 D5 E5 D5:4 G5
Cmaj7   D5 E5 B4 A4 B4 E5 B4 A4
D       D5 B4 G4 B4:6 G4 A4
G       A4:4 D5 G5 D5:4 G5 A5
Bm7     G5:6 B5 A5 B5 A5 D5
Am7     E5 D5 G5 D5:4 D5 G5 D5
D7      B4:4 A4:3 -:1 A4:4 - D5

G       D5 D5:4 B4 D5 B4 D5:4
Bm7     A4 A4 D5:4 E5 G5:4 E5
Am7     D5 D5 G5 D5:3 G5:1 D5:3 G5:1 G5
D7      E5:3 E5:1 G5 B4 A4:4 B4 G5
G       E5 E5 D5 E5 D5 E5 D5:4
Em7     A5:4 A5 G5 A5 G5:4 A5
Cmaj7   E5 E5 D5 G5 D5 G5 D5 D5
D       B4 B4 A4 G4:6 A4 G4

G       D5:4 G5 A5 G5:4 A5 B5
Em7     A5:6 G5 D5 G5 D5 G5
Cmaj7   E5 D5 B4 D5:4 D5 B4 D5
D       B4:4 A4:3 G4:1 A4:4 G4 A4
G       G5 D5:4 E5 D5 E5 G5:4
Bm7     A5 G5 D5:4 G5 D5:4 G5
Am7     E5 D5 B4 A4:3 B4:1 D5:3 B4:1 A4
D7      G4:3 A4:1 D5 D5 A4:4 D5 D5

"""),
    Theme("Cleared", 158, "summit", "stack", "horn", """
F       F4 F4 C5 F4:6 C5 D5
Dm7     E5:4 F5 F5 F5:4 F5 D5
Bb      C5:6 Bb4 A4 Bb4 A4 G4
C       A4 C5 D5 C5:4 C5 D5 C5
Am7     A4:4 A4:3 C5:1 A4:4 C5 D5
Dm7     C5 D5:4 E5 D5 E5 F5:4
Gm7     F5 D5 C5:4 D5 C5:4 Bb4
C7      A4 G4 F4 C5:3 F4:1 G4:3 F4:1 C5

Am7     F5:3 F5:1 D5 E5 F5:4 E5 D5
Dm7     D5 D5 C5 Bb4 A4 Bb4 C5:4
Gm7     G4:4 G4 A4 Bb4 G4:4 Bb4
C7      A4 A4 C5 D5 C5 D5 C5 C5
F       Bb4 Bb4 G4 A4:6 C5 A4
Dm7     D5:4 D5 E5 F5:4 D5 F5
Bb      F5:6 F5 D5 E5 C5 E5
C       C5 C5 D5 C5:4 A4 C5 D5

F       F4:4 A4:3 D5:1 A4:4 D5 C5
Dm7     A4 G4:4 F4 G4 F4 C5:4
Bb      Bb4 A4 A4:4 A4 A4:4 G4
C       F4 C5 D5 E5:3 D5:1 C5:3 D5:1 E5
Am7     F5:3 D5:1 E5 D5 D5:4 E5 D5
Dm7     C5 A4 G4 F4 A4 G4 F4:4
Gm7     C5:4 Bb4 A4 Bb4 A4:4 G4
C7      F4 C5 - F4 - C5 - F4

"""),
    Theme("Gyroscope", 171, "orbit", "pulse", "prism", """
Bm7     B4 F#5 D5 F#5:4 F#5 D5 F#5
A       D5:4 B5:3 F#5:1 B5:4 F#5 G5
Gmaj7   A5 F#5:4 D5 F#5 D5 F#5:4
F#7     E5 D5 C#5:4 D5 C#5:4 B4
D       B5 F#5 D5 F#5:3 D5:1 F#5:3 D5:1 F#5
A       D5:3 F#5:1 A5 B5 F#5:4 A5 B5
Em7     B4 D5 F#5 D5 D5 F#5 D5:4
F#7     F#5:4 E5 D5 E5 D5:4 C#5

D       A5 A5 G5 F#5 D5 F#5 G5 D5
A       E5 E5 G5 B5:6 A5 B5
Em7     A5:4 A5 G5 F#5:4 D5 F#5
F#7     C#5:6 C#5 D5 E5 F#5 E5
Bm7     A5 A5 B5 G5:4 F#5 G5 B5
A       G5:4 G5:3 F#5:1 E5:4 C#5 E5
Gmaj7   D5 D5:4 G5 F#5 D5 F#5:4
F#7     D5 D5 C#5:4 F#5 D5:4 F#5

Bm7     B4 D5 F#5 A5:3 F#5:1 D5:3 F#5:1 A5
A       B5:3 -:1 A5 F#5 -:4 A5 F#5
Gmaj7   G5 F#5 D5 F#5 F#5 D5 F#5:4
F#7     E5:4 D5 E5 D5 E5:4 F#5
D       B5 A5 F#5 G5 F#5 A5 F#5 G5
A       F#5 E5 D5 E5:6 D5 C#5
Em7     B4:4 D5 F#5 D5:4 F#5 B4
F#7     F#5:6 A5 - A5 - F#5

"""),
    Theme("Magma", 173, "rock", "guitar", "reed", """
Em      B4 E4 E5:4 E4 E5:4 E5
C       E5 B4 D5 B4:3 D5:1 B4:3 D5:1 B4
D       G4:3 F#4:1 E4 G4 F#4:4 E4 G4
B7      B4 B4 B4 E5 B4 B4 E5:4
Em      E4:4 B4 D5 B4 D5:4 E5
G       E5 B4 D5 B4 D5 B4 D5 B4
Am      A4 G4 B4 G4:6 B4 G4
B7      E4:4 G4 F#4 G4:4 F#4 B4

Em      E5:6 E5 E5 C5 D5 C5
G       C5 C5 B4 B4:4 C5 B4 B4
Am      G4:4 G4:3 A4:1 B4:4 G4 B4
B7      E5 E5:4 D5 C5 B4 C5:4
Em      E5 E5 D5:4 C5 D5:4 C5
C       C5 C5 B4 C5:3 B4:1 C5:3 B4:1 B4
D       A4:3 A4:1 B4 E4 B4:4 E4 B4
B7      G4 G4 F#4 E4 B4 E4 F#4:4

Em      E4:4 B4 E4 B4 E4:4 B4
C       B4 G4 D5 E5 D5 G4 D5 E5
D       E5 E5 C5 E5:6 C5 B4
B7      G4:4 B4 C5 B4:4 C5 B4
Em      D5:6 C5 D5 C5 D5 B4
G       B4 G4 A4 B4:4 G4 A4 B4
Am      E4:4 G4:3 E4:1 G4:4 E4 F#4
B7      E4 B4:4 - B4 - B4:4

"""),
    Theme("Fulminate", 180, "ice", "reed", "stack", """
Dm7     D5 E5 B4 E5 E5 B4 E5:4
E7      G#5:4 A5 A5 A5 A5:4 E5
Am7     E5 C5 A4 A4 A4 C5 A4 A4
C       B4 C5 E5 C5:6 E5 A5
Fmaj7   A5:4 F5 E5 F5:4 E5 D5
Bm7b5   F5:6 G#5 E5 G#5 E5 C5
E7      B4 D5 B4 G#5:4 D5 B4 G#5
Am      E5:4 C5:3 A4:1 C5:4 A4 E5

Fmaj7   F5 F5:4 C5 E5 F5 E5:4
Bm7b5   G#5 G#5 A5:4 F5 E5:4 F5
E7      F5 F5 E5 A5:3 G#5:1 A5:3 E5:1 G#5
Am      E5:3 E5:1 C5 B4 A4:4 B4 C5
Dm7     A5 A5 G#5 E5 E5 E5 G#5:4
E7      C5:4 C5 G#5 F5 E5:4 F5
Am7     E5 E5 D5 B4 E5 B4 D5 E5
C       G#5 G#5 A5 G#5:6 E5 G#5

Dm7     A4:4 B4 E5 B4:4 E5 A5
E7      G#5:6 A5 E5 A5 E5 F5
Am7     E5 D5 C5 B4:4 D5 C5 B4
C       D5:4 B4:3 E5:1 B4:4 E5 C5
Fmaj7   A5 F5:4 E5 F5 E5 G#5:4
Bm7b5   A5 G#5 E5:4 G#5 E5:4 C5
E7      E5 D5 C5 B4:3 C5:1 D5:3 C5:1 B4
Am      A4:3 E5:1 - A4 E5:4 - A4

"""),
)
