# Party Cart — Handoff Notes

Updated: 2026-11-02
Project: `C:\Users\Lenovo\OneDrive\Desktop\Kuliah\Game Developer\Party Cart Project\party-cart\PartyCart`

## Project and collaboration context

- This is a Unity kart racing game called **Party Cart**, with a cheerful, playful party-racing style. The established UI direction is Pit Pass inspired: dark teal, warm cream, bright yellow accents, ticket/race graphics, and the Bangers display font.
- The user prefers practical Indonesian updates and wants the actual Unity project checked before claiming something is implemented or tested. Be especially careful with storage: inspect first, explain the exact target, and do not delete files or change Git/Codex settings without explicit authorization.
- Distinguish visual ideas/references from changes actually implemented in the project. The user has often asked for visuals first, then separately approved implementation.

## Game work discussed in this chat

The project has had requests and reported work around:

- Making MainMenu and Finish UI visually consistent, including the winner display and removal of unwanted labels.
- Race standings styled like a race lineup, randomized AI racer names, and animated position changes. The player's position should be based on actual progress so it does not show the player ahead while still behind.
- A smoother finish: keep driving after crossing the line while the finish panel/countdown appears.
- A short camera-only race intro: first show the player's kart, then opponents, with smooth camera movement.
- Improving driver/car appearance and fixing wheel/fender rotation behavior, plus investigating character jitter and performance.
- A proposed map-then-character selection flow after pressing Play. Selection was approved as an idea; verify the current checkout before assuming it is integrated.
- Drift and mini-boost were requested. The user could not fully test drifting because the current map has few turns. Race audio and feedback were also requested, but storage was prioritized first; verify the current code before assuming either feature is implemented.

## Storage incident — current priority

The user reported that C: went from about 80 GB free to nearly full. An earlier, explicitly approved cleanup targeted only inactive temporary files inside the repository's `.git/lfs/tmp` folder.

- That cleanup removed 1,521 old/inactive temporary files totaling about 88.81 GB, while retaining two recent/open files.
- The cleanup did **not** target Unity scenes, scripts, assets, the Git index/HEAD, or `.git/lfs/objects`. A safety check confirmed important Unity project files and Git/LFS data remained present at that time.
- The temporary folder later grew again, so the cause has not been permanently fixed.

### Strongest cause evidence so far

A read-only process sample found the Codex desktop process (`ChatGPT.exe`) repeatedly launching Git checks against the PartyCart repository, about once per second. The checks included `git diff` over tracked project paths, and Git launched `git-lfs.exe filter-process` beneath those diff processes. `.git/lfs/tmp` was observed regrowing (one snapshot showed about 7.93 GB in 117 files, with about 80.95 GB free on C:).

This makes repeated Codex Git diff/review activity interacting with Git LFS the strongest observed trigger for the renewed temp-file growth. The exact reason temporary files remain behind (for example, cancellation/cleanup behavior versus how a particular asset is filtered) was **not confirmed**. Do not present it as a proven upstream bug or claim the problem is permanently fixed.

The last attempt to run follow-up read-only checks was stopped by a tool usage/approval limit before the command executed. No Git configuration was changed and no additional files were deleted in that attempt. The disk-space readings above are historical snapshots, not a current measurement.

## Suggested next steps for the next agent

1. Resume with read-only checks once command access is available. Re-measure C: free space and `.git/lfs/tmp` size/count before drawing conclusions.
2. Verify the attributes of the specific large model/asset paths included in the repeated diffs, and capture whether the Git/LFS processes exit normally or are repeatedly canceled. Keep output small and avoid launching another broad/repeating diff scan.
3. If reproducing, monitor only the exact `.git/lfs/tmp` path and process tree for a short bounded interval. Do not delete active files.
4. Explain the evidence and propose a precise prevention/fix. Do not edit global Git/Codex settings or delete more files until the user explicitly approves that concrete change.
5. Keep feature work such as audio/feedback paused until the storage issue is understood or the user redirects priority.

## Important Unity safety distinction

The observed growth was in Git LFS temporary storage under `.git/lfs/tmp`; it was not evidence that Unity itself filled the drive or that the Unity project was damaged. The previous cleanup preserved the project and LFS object store, but check the current filesystem state before making a fresh safety claim.
