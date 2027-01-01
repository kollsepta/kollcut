<div align="center">
  <a href="https://github.com/kollsepta/kollcut/releases/download/v1.7.1-beta/KollCut-Beta-1.7.1-Windows-x64.zip"><img width="350" alt="Download KollCut for Windows (64-bit ZIP)" src="https://img.shields.io/badge/Download%20KollCut-Windows%20x64-68E3C0?style=for-the-badge&amp;labelColor=252629"></a>
  <p><strong><a href="https://github.com/kollsepta/kollcut/releases/download/v1.7.1-beta/KollCut-Beta-1.7.1-Windows-x64.zip">Download Beta 1.7.1 (ZIP)</a></strong> · <a href="#installation">How to install</a></p>
  <img src="assets/film-eater.png" width="136" alt="Film Eater, the KollCut fox biting a strip of film">
  <h1>KollCut</h1>
  <p><strong>Cut the retakes. Keep the reaction.</strong></p>
  <p>Free video editing for commentary, reactions and stream highlights.</p>
  <p>
    <a href="https://github.com/kollsepta/kollcut/issues"><img alt="Report an issue" src="https://img.shields.io/badge/Report%20an%20issue-43464B?style=for-the-badge"></a>
    <a href="https://ko-fi.com/kollsepta"><img alt="Support KollCut on Ko-fi" src="https://img.shields.io/badge/Support%20on%20Ko--fi-E84855?style=for-the-badge"></a>
  </p>
  <p><a href="#quick-cut">Quick Cut</a> · <a href="#advanced">Advanced</a> · <a href="#conform">Conform</a> · <a href="#installation">Installation</a> · <a href="#compatibility">Compatibility</a> · <a href="#shortcuts">Shortcuts</a></p>
</div>

I built KollCut for the moment you realize the line you cut half an hour ago was actually worth keeping. On **Main**, the recording you analyze, a cut turns red. Select it and press **Delete** to bring it back, even after dozens of other edits.

— [Kollsepta](https://www.youtube.com/@kollsepta)

**Beta 1.7.1** · [Release notes and checksums](https://github.com/kollsepta/kollcut/releases) · [Build from source](BUILD.md) · [Community license](LICENSE.md)

| If you want to… | Start here |
| --- | --- |
| Trim pauses and retakes from a long recording | [Quick Cut](#quick-cut) |
| Keep the video playing while you mute a mic mistake | [Audio track setup](#which-audio-tracks-should-i-choose) |
| Add replays, images and music | [Advanced](#advanced) |
| Keep every frame of a replay across a cut | [Conform](#conform) |

## Quick Cut

![Quick Cut showing the edit list, microphone, protected source audio and excluded combined mix](assets/review.png)

*This 18-second recording plays for 14.5 seconds after two cuts. The blue section mutes the microphone while the other audio keeps playing.*

1. Choose **Quick Cut** and import your recording. Choose **Automatic editing** for a first pass.
2. Listen to the tracks and tell KollCut which ones to follow. For a typical OBS reaction recording, use the example below.
3. Choose how much to review. **Always cut** applies suggestions immediately. Choose review when unsure to check uncertain decisions, or review all to decide every edit yourself.
4. Open **All edits** for the complete list or **Edit Review** for flagged suggestions. Use **Play Clip** to hear a selection and **Play Original** to compare.
5. Click a red section on Main and press **Delete** to restore it. Select a kept section and press **Delete** to skip it.
6. Add subtitles or background music if you want them. Preview the edit, save the project, then choose **Share MP4** to export.

### Which audio tracks should I choose?

| What you recorded | Choose | What happens |
| --- | --- | --- |
| Your microphone | **Follow voice** | KollCut listens here for speech, pauses and retakes. |
| The video you’re reacting to | **Protect audio** | While this track is active, automatic edits can mute your mic and keep the video running. |
| Game audio you want in the finished edit | **Keep synced** | The audio follows your cuts without influencing detection. |
| A combined mix of tracks already included | **Exclude** | Avoid hearing the same audio twice. |

These choices depend on what’s recorded on each track. If your mic and the source are mixed into a single track, you can’t mute just your mic using track controls.

## Advanced

![Advanced mode with a badge above a replay, fade handles, clip audio, three Main tracks and music](assets/layers.png)

*The fox badge and replay sit on separate tracks above Main. Drag the white triangles on the replay to adjust its fades. Music runs along the bottom.*

Choose **Manual editing** to start with ordinary clips, or use **Analyze for Main** to turn a recording into the project’s main timeline. **Analyze Clip** lets you review a supplementary clip separately.

### Conform

Imagine you add an eight-second replay starting at **0:02**. Main skips from **0:05 to 0:08**. Without Conform, playback jumps three seconds into the replay too.

Select the replay and click **Conform** above the timeline. Compare the timers below at the same playhead position, **0:08.5** on Main. The replay clock pauses during the skipped section and resumes on the next frame when Main continues.

| Before Conform | After Conform |
| --- | --- |
| ![At 8.5 seconds on Main, the replay timer reads 6.5 seconds](assets/beforeConform.png) | ![At the same position, the conformed replay timer reads 3.5 seconds](assets/afterConform.png) |
| The timer reads **6.5 s**. The replay ends at **0:10**. Viewers miss three seconds. | The timer reads **3.5 s**. The replay ends at **0:13**. Viewers see all eight seconds. |

Use Conform for a replay, a timed image or an animation that should play through uninterrupted. Leave it off when an overlay needs to follow the original recording’s clock. Music conforms by default.

### More editing tools

| Goal | How to do it |
| --- | --- |
| Reuse part of the recording | Select a range on Main, right-click inside it and choose **Create clip**. The new clip references your original file and retains the range’s cuts. |
| Crop one side | Right-click the preview, choose **Crop**, then drag an edge. Drag a corner to crop two edges. Press **Esc** when finished. |
| Edit several layers together | Ctrl-click the events and choose **Join clips** from the context menu. Reopen the group to adjust its layers. |
| Change speed | Hold **Ctrl** and drag a clip edge. Drag inward to speed up or outward to slow down. |
| Keep dialogue clear | Adjust individual track levels or mute background music during an event. The mute follows the event when you move it. |
| Add captions | Open **Subtitles**, choose the tracks, review the wording and adjust font, color, size and position. Export a separate SRT file if needed. |
| Change the framing | Open **Project settings** for landscape, portrait or square output. Lower preview resolution or frame rate for smoother editing without changing export quality. |

## Installation

1. [Download KollCut Beta 1.7.1 for Windows (64-bit ZIP)](https://github.com/kollsepta/kollcut/releases/download/v1.7.1-beta/KollCut-Beta-1.7.1-Windows-x64.zip). **Code → Download ZIP** also includes the same setup launcher and Runtime folder alongside the source.
2. Extract the **entire ZIP** into a writable folder. Keep the **Runtime** folder beside **KollCut.exe**.
3. Open **KollCut.exe** and choose **Download and open**. Allow about **1.5 GB** of downloads and **3 GB** of free space for setup, plus room for your projects and exports.
4. Setup checks the downloaded components against their expected SHA-256 hashes. If a download stops, reopen the launcher to retry.

Editing and speech recognition run locally. The package lists download sources in **Components.txt**.

> **Unsigned beta.** Your system may show an unknown-publisher warning. Check the download source and compare the ZIP’s SHA-256 checksum with the release notes when provided. If the values differ, don’t run it.

<details>
<summary>How to check a ZIP on Windows</summary>

Open PowerShell in the download folder. Compare the result with the SHA-256 in the [release notes](https://github.com/kollsepta/kollcut/releases/tag/v1.7.1-beta).

~~~powershell
Get-FileHash -Algorithm SHA256 ".\KollCut-Beta-1.7.1-Windows-x64.zip"
~~~

Compare the full hash with the one published for that exact version.

</details>

## Compatibility

**KollCut has only been thoroughly tested on Windows with AMD hardware.** Other configurations need more testing.

| Setup | Current experience |
| --- | --- |
| Windows 10 or 11, 64-bit | Setup requires .NET Framework 4.8 and the [Microsoft Visual C++ x64 runtime](https://aka.ms/vs/17/release/vc_redist.x64.exe). |
| Linux through Wine | KollCut may work through Wine. Installation, media import, playback and export still need testing. Please include your distribution and Wine version when reporting results. |
| NVIDIA, Intel or CPU encoding | These options are available for testing. If hardware encoding fails, try CPU encoding in **Settings → Performance and export**. |

Keep your original media and back up your project before trying a new beta. A saved project references the files on your computer. Moving or deleting them can prevent the project from reopening correctly.

## Shortcuts

| Shortcut | Action |
| --- | --- |
| Space | Pause or resume playback |
| S | Split at the playhead |
| Delete | Toggle a Main section between kept and skipped, or remove a selected clip |
| M | Mute or unmute the selected Main audio segment |
| Ctrl + click | Select multiple events |
| Ctrl + Z / Ctrl + Y | Undo / redo |
| Ctrl + S / Ctrl + Shift + S | Save / save as |
| Mouse wheel | Zoom around the pointer |
| Alt + drag | Temporarily bypass snapping |

Open **Help → Keyboard shortcuts** for more.

## Feedback and roadmap

[Report a bug or suggest a feature](https://github.com/kollsepta/kollcut/issues). Include your KollCut version, operating system, CPU and GPU, what you were doing, and what happened. For playback problems, include the recording’s resolution, frame rate and audio track count. Remove personal information from screenshots and logs before posting.

Current priorities are reliable project recovery, smoother playback on long recordings, and wider hardware and Wine testing. Feedback from real editing sessions will help set the order.

The beta is free to use. This repository hosts downloads, documentation and feedback. KollCut is **semi-open source** (source-available under the [KollCut Community License](LICENSE.md)). You can earn money editing videos, modify the code and share free, clearly labeled community builds with their source. Selling the software or passing a fork off as official is prohibited. See [BUILD.md](BUILD.md) to build your own copy. Official releases are maintained by Kollsepta.

If KollCut saved you an evening of editing, you can [support development on Ko-fi](https://ko-fi.com/kollsepta).
