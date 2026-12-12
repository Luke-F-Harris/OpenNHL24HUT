# R-031: circle on the on-screen keyboard also leaves the screen behind (T-086)

Closed 2026-12-12 by owner decision, on the agent's recommendation. No new test was run.

## Question

Why can the circle button on the on-screen keyboard also leave the screen behind it, and
does it happen with a real controller?

## Method

None beyond the earlier observation in R-016 (simulated button presses). The owner did not
do the real-controller test this task asked for.

## Evidence

R-016, run A: of 4 circle presses, twice only the keyboard closed and twice the game also
left the name screen for the main menu. The log showed "ImeDialog Cancel" all four times.
No crash.

## Conclusion

Cause: **not determined**. Likely (low to medium confidence): the emulator closes the
keyboard on the press (`ime_dialog_ui.cpp`, `FinishDialog`) while the button is still held,
and the game then reads the same press. Not shown, and not tried with a real controller.

## Proposed change

None now. The keyboard is seen when naming a new team. If it becomes a nuisance: vary the
length of a simulated press, then consider an emulator change (needs owner approval).
