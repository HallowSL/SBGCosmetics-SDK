# Clubs and Balls

## Golf balls

- **Fit To Game Size** scales the ball to the game's ball size (about 0.30 m across).
- **Center On Origin** centres the mesh so it doesn't wobble when it rolls.
- **Model Scale** multiplies the result if you want it bigger or smaller.

## Clubs

The game's clubs are 1.0–1.3 m long. The grip is at the origin, the shaft runs along +Z, and the head points towards +Y.

- **Auto Align Club** finds the club's longest axis, treats the wider end as the head, and turns and moves the model to match: grip at the origin, head towards +Y.
- **Fit To Game Size** scales it to the game's average club length (about 1.12 m).

If Auto Align Club picks the wrong end (for example a club with a very wide grip), turn it off and set the rotation on your prefab yourself.

Next: [Costumes](Costumes)
