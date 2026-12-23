# Versions

**VERSIONS** in the main menu (also in **Preferences > UPDATES**) lists every version of DLS Workbench from 1.7.0 on, newest first, and can install any of them: a newer one, or an older one to go back to. The list comes from GitHub, so it needs the internet.

![The VERSIONS page](images/versions.png)

## The list

Each line has the version, the day it came out, and a label:

| Label | Means |
|---|---|
| **INSTALLED** (green) | The one you have. When it's also the newest, the right side says so. |
| **LATEST** (blue) | The newest one. |
| **NEWER** | Newer than yours. |
| **OLDER** (dim) | Older than yours. |

A version in **yellow** has a known problem. Click a line to see, on the right, what that version is about, its notes, and any known problem, such as *"Chips with SWITCHES, DIAL, NUMBER PAD, LED BAR, DICE or TEXT SCREEN on them aren't drawn properly. Fixed in 1.10.0."* for 1.9.0. **RELEASE PAGE** opens its page on GitHub, with everything in it.

Versions before 1.7.0 aren't listed: they can't install themselves.

## Changing version

- **UPDATE TO** a newer version works like the update offered in the main menu: the game downloads it, checks it, closes, puts it in place, and opens again.
- **INSTALL** an older version asks first, and **backs up your projects** before it changes anything, to a new folder beside them called `Backup before 1.10.0 (from 1.12.0) <date and time>`. The page shows where. If the backup can't be made, nothing is installed.

Either way, if the download fails, nothing has changed, and the game says so.

An older version is never offered as an update. To come back to the newest one, use **UPDATE** in the main menu of the older version (from 1.7.0 on, they all have it).

## Your chips in an older version

- **From 1.12.0 on**, a chip keeps anything that a version doesn't know about. Go back to 1.12.0 from a later version, change a chip and save it, and the parts the later version added are still there when you go forward again. They're only lost if you delete them.
- **Versions before 1.12.0** leave out what they don't know about when they save a chip. That's why the backup is made: it has everything.

Settings for every project (since 1.12.0) are in the game's own settings file, which older versions don't read. Each project also keeps its own copy, which older versions use.

## Known problems

The known problems come from [`versions.json`](../versions.json) in this repository, so they can be added after a version is out. If GitHub can't be reached for that file, the list still shows, without them.
