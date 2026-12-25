# Original audio

These are the game's first music and laser recordings. They are kept here, unchanged, but switched off.

| Recording | Where it was used |
|---|---|
| game project main menu | Main menu, tutorials and minigames |
| game project main kitchen screen music | Kitchen Prep, the first story scene and the Battlegrounds |
| game project alien title screen music | Opening cutscene |
| alien lazer sound effect for battle scene | Alien shots in the Battlegrounds and tutorials |
| game project battle scene correct version | No scene |

The original sound effects have no files: the game synthesized them. That code is kept in `Assets/Scripts/Polish/OriginalAudio.cs`.

## Bring the original audio back

In `Assets/Scripts/Polish/OriginalAudio.cs`, change `Switch` to `true`. The original recordings and effects play again, and the new music, ambience and effects stay silent. The new audio is still included in builds, because it is in a `Resources` folder.

While the switch is off, `Assets/Editor/OriginalAudioStripper.cs` leaves these recordings out of builds so players don't download audio they can't hear.

Don't rename the recordings: `OriginalAudio.cs` recognizes them by name.
