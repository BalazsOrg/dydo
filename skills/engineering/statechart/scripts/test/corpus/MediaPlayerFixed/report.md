# MediaPlayerFixed

TLC reached 11 states and 57 steps. The chart draws 7 states and 13 arrows.
The step a call comes in can change Playback and Volume at the same time. It can also change just Playback or just Volume.
The step you press stop can change Playback and Volume at the same time. It can also change just Playback.
The step the track ends can change Playback and Volume at the same time. It can also change just Playback or just Volume.

## Rules that hold
TypeOK, LoudWhenStopped, NoDeadlock
