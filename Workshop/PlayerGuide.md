# HaxBuildHelper · Flight Display

Give the pilot a dedicated screen for ship statistics.

**This item adds a 1.5 m flat LCD with its own build-menu entry. The Ship Info report requires the separate HaxBuildHelper plugin.**

## Install the block content

1. Subscribe to the Workshop item when available. Allow Steam to finish downloading it.
2. Enable HaxBuildHelper for a new single-player Creative world or a copy of an existing save. This preview targets Space Engineers 2 **4.1.1.97** on Windows. The other Hax mods are optional.
3. Open **G** and search for **Hax Flight Display**. Place the panel, enter a short checklist, then sit down to check the viewing angle and font size.

- Mount the Hax Flight Display where you can see it from the pilot seat.
- Use standard LCD text and image controls to label the panel or write a preflight checklist.

## Use the companion plugin

How much ore can you take home before your miner struggles to climb? The companion plugin compares lift in air and space, estimates stopping distance and turn time, and can put a live report on an LCD.

**Before you run it** — A plugin runs code with access to your computer. Only use a build you trust. The Workshop download contains no plugin DLL. These controls apply to the separate local test build.

If you have the source checkout, follow the build steps in the mod README. Close SE2 and launch with `./Start-Mod.ps1 -WithPlugin` from the mod folder in PowerShell 7. Use the local project in a separate test world with the equivalent Workshop copy disabled.

1. Open the terminal on a grid you own and select **Grid → Ship Info**. Start in the pilot seat so the axes match your view.
2. Open **Air vs space**, **Payload** and **Turn**. A thrust-to-weight ratio of 1.00 only holds level. Use **Test at 1g** in space to check your design.
3. On a completed display select **Text and Image** and remove all images. Leave the dedicated panel blank or set its entire text to `[HaxBuild:Thrust]`. Select **Start LCD**. **Stop LCD** leaves the last reading visible.

## Limits and troubleshooting

The ascent estimate assumes a vertical climb without drag. Clearing the air does not guarantee orbit. The last LCD report can persist in a save. Restore the tag or clear the dedicated panel before restarting updates.

- **Missing block** — Check the world’s active mods, restart SE2 after the download, then search for **Hax Flight Display**.
- **Block visible, extra controls missing** — Check how you launched SE2 and whether the plugin was built for your game version. A normal Workshop launch supplies the content alone.
- **Reporting an issue** — Include the game build, mod version or update date, whether you used the plugin, the steps you took and what happened. Remove identifying details from screenshots and logs.

## Update or remove

Keep a separate backup before changing mods. Stop LCD updates and copy any panel text you want to keep. Remove the custom blocks on a copy of your save while the content is still enabled. Save, exit and reopen that copy with the mod disabled. Check the grid before unsubscribing. To disable the local plugin, quit the game and start normally through Steam without the plugin launch option.
