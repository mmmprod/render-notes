# Render Notes

**Stop typing "the thing on the left, around second 3, looks weird."**
Pause, circle it, say what's wrong. Your AI assistant gets the exact frame, the exact spot and your exact words.

[Français](README.fr.md)

![A note on a frame: the spot is circled, the comment sits beside it, stars rate the whole shot](docs/note.jpg)

### [⬇ Download for Windows](../../releases/latest)

Free, open source, no account. Nothing leaves your PC.

## What it does for you

**Notes a machine can act on.** Every note saves the frame number, the timecode, the position in pixels, the marked image, a clean close-up and your text, in a plain `NOTES.md`. Tell Claude, or any assistant that can read a folder, "read my notes", and it knows precisely what to fix.

**Drawings you can correct.** Circle by hand, like on paper. Wrong spot? Drag its number, or the point itself, somewhere else; pull an arrow by either end. Wrong frame? Drag the number along the timeline. The images and the text for Claude follow. *Undo* goes back one step, *Erase* removes the drawing you clicked, even on a note you already added.

**It keeps what is good, too.** Set an In and an Out, press *Perfect*, and that section is flagged "keep as is". No more fixing one thing and losing another.

**Continuity errors, side by side.** Freeze a frame from one shot, open another, circle what doesn't match, tick the reason: lighting, wardrobe, eyeline, crossed the line.

![Two shots compared side by side, with the reasons ticked](docs/continuity.jpg)

**Your taste, in stars.** Is it what you asked for? Lighting, visual quality, environment, props and set accuracy, directing, acting, actor likeness, consistency and logic, physics. Rate what matters, skip the rest, get an overall mark. Over time, your notes say what you like.

**Keep, don't keep, redo.** One click per take. Back in the list, kept takes are outlined in green, rejected ones in red, the ones to redo in orange, each with its overall mark and its resolution. Right-click a take to copy its rating, right-click another to paste it. The same take in 480p, 1080p and 4K? Rate one: the app compares the pictures, not the file names, and carries the rating over to the others. When it isn't sure, it asks. At the top of the list, tick what you want to see: kept, rejected, to redo, to decide, 480p, 720p, 1080p, 4K. *Best rated* ranks your takes by the criteria you tick, one or several, best first. Your assistant reads the same decision.

**A tidy pile of takes.** Tick a take to open its folder in File Explorer or give it a name that means something: its notes, stars and decision follow, and the old name stays written in the notes. Tick the bad ones and discard them together: they go to the Recycle Bin, and the app warns you if one of your documents still uses them.

![Several takes ticked, ready to discard together](docs/takes.jpg)

Frame-by-frame stepping, 100% zoom, arrows, dictation with Windows + H, automatic saving, and it reopens right where you left off. Minimized, it lets go of your videos and goes to sleep; it wakes up on the same frame. English and French, in Settings.

## Install

1. [Download the zip](../../releases/latest) (`RenderNotes-….zip`), then right-click it and choose **Extract All**.
2. Double-click **Install Render Notes**.
3. Windows asks for permission once. Say yes: the app opens.

If Windows shows "Windows protected your PC", click *More info*, then *Run anyway*. It says that about any app whose publisher it doesn't know yet, and this one is young. You can [check the download yourself](#check-it-yourself) first.

Needs 64-bit Windows 10 (version 2004 or later) or Windows 11. To uninstall: Start menu, right-click Render Notes, *Uninstall*. Your notes stay in your folder.

## Why you can trust it

- **It cannot go online.** The app runs in the Windows app sandbox and asks for no permission at all, not even Internet. Windows itself blocks the rest.
- **It only sees the folders you give it**, through the Windows folder picker, and what is inside them. Not your documents, not your desktop. Change or remove a folder in *Settings*: its takes leave the list, their notes stay.
- **The installer leaves nothing behind.** Windows only installs apps signed by a certificate it trusts. The [script](installer/install.ps1), which is short and commented, trusts this one while the app installs, then removes it. The signing key is destroyed after each build, so nobody can reuse it.
- **You get what you see here.** GitHub builds each release from this code, installs it on a fresh Windows, opens it, and only then publishes it.

### Check it yourself

With the [GitHub command line](https://cli.github.com), this proves that the zip was built here, from this code:

```
gh attestation verify RenderNotes-2.9.5.zip --repo mmmprod/render-notes
```

Found a security problem? See [SECURITY.md](SECURITY.md).

## Good to know

- Videos: mp4, mov, m4v, webm, mkv, in H.264 or VP9. Images: png, jpg, webp. Editing codecs such as ProRes don't play.
- Notes go in a `NOTES_RENDUS` folder, inside the folder you chose. `INDEX.md` lists them, most recent first.
- In fragmented MP4 files, a jump can land one or two frames off.
- Once added, a side-by-side comparison keeps its drawings: to change them, delete the note and redo it.

## For developers

| Folder | What is in it |
| --- | --- |
| `app/` | the Windows app: UWP, .NET 10, a page shown in WebView2 |
| `noyau/` | the core, with nothing specific to Windows, and the page itself (`noyau/ecran/index.html`) |
| `installer/` | what the zip runs |
| `essais/` | the tests; every video in them is synthetic |
| `temoin/` | version 1.5, in Go, kept as a reference: both must write the same notes |

Comments in the code are in French. To try the core and the page without Windows:

```
dotnet build essais/serveur -c Release -o out
node essais/ici/langue.js out/Serveur essais/videos work
```

Ideas and bug reports are welcome in the issues. Pull requests are not accepted for now, so that every line people install has been checked by the same hands.

## License

[GPL 3.0](LICENSE), with an [exception](LICENSE-EXCEPTION.md) for the Microsoft components it is built on: use it, study it, change it, share it. If you distribute a modified version, its code stays open too. Components by others are listed in [THIRD-PARTY.md](THIRD-PARTY.md).

Made by [MMMprod](https://www.youtube.com/@mmmprod). Pictures on this page show excerpts of *Sintel*, © Blender Foundation, [durian.blender.org](https://durian.blender.org), [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/); the comments on them are examples.
