# LoginParallel

TLC reached 12 states and 29 steps. The chart draws 7 states and 10 arrows.
The step ThePasswordIsWrong can change Session and Tries at the same time. It can also change just Session or just Tries.
The step ThePasswordIsRight can change Session and Tries at the same time. It can also change just Session or just Tries.

## SignedInWhileLocked breaks
The shortest path has 5 steps:
0. Session Signed out, Tries No wrong tries
1. ThePasswordIsWrong: Session Signed out, Tries 1 wrong try
2. ThePasswordIsWrong: Session Signed out, Tries 2 wrong tries
3. ThePasswordIsWrong: Session Signed out, Tries Locked out
4. YouSubmitAPassword: Session Checking the password, Tries Locked out
5. ThePasswordIsRight: Session Signed in, Tries Locked out

## Rules that hold
TypeOK, NoDeadlock
