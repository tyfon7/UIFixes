# Changelog

## 7.0.0 - SPT 5.0

UI Fixes 7.0.0 is the SPT 5.0 port of the 6.0.5 client/server mod. It targets EFT 1.3.5.1, Unity 6 IL2CPP, BepInEx 6, and .NET 10.

### Platform

- Retargeted the client plugin from BepInEx 5 / Mono to `BasePlugin` and BepInEx 6 IL2CPP.
- Retargeted the server mod to SPT 5.0 (`~5.0.0`) and the current server package layout.
- Switched package sources to the SPT 5.0 / Tushonka feeds used by this client.
- Added IL2CPP helpers for pointer equality, grid addresses, task conversion, and component construction.
- Custom MonoBehaviours now use the required IL2CPP `IntPtr` constructors.
- Harmony transpilers are not used. Patches that depended on inlined methods were moved to the live declaring method.
- Plugin GUID remains `com.tyfon.uifixes`. Client and server version are `7.0.0`.

### Carried forward from the 6.0.5 line

- All existing UI Fixes features from 6.0.5, including multi-select, flea history, inspect tools, trader helpers, hideout helpers, and raid QoL.
- Trader avatar / quest hand-in indexing from the performance fork, so opening traders and the tasks screen does not rescan the whole inventory for every icon.

### IL2CPP runtime fixes

- Plugin load no longer dies on dialog, error screen, enum registration, task serializer, weapon-modding cursor, or constructor matching failures.
- Right-click Inspect works again. Tag interaction lists are returned as IL2CPP lists instead of managed iterators.
- Context menus that used custom `ContextInteractions<T>` enums are rebased onto `ContextInteractions<EItemInfoButton>` so hovering Unload Ammo no longer crashes the client.
- Magazines, insurance, repair, and open-all menus register as valid IL2CPP types.
- Trader assort and stash grids render again. Settings that used `UnityEngine.PlayerPrefs` now use a file-backed prefs store, because PlayerPrefs fails to initialize on this client.
- Opening the flea no longer crashes. Locked-offer quest names are parsed with managed `System.Text.Json` instead of IL2CPP Newtonsoft types on a thread-pool continuation.
- Transfer item screens can close without the confirmation dialog when that setting is off. The close path no longer re-enters `CloseScreenInterruption`.
- Multi-select move, highlight cleanup, and leftover no-fit borders were repaired for IL2CPP object identity and pooled item views.
- Grid placement uses the live cell size and backing fields. Most stash cells place correctly; a remaining edge cell can still pick a neighboring slot.
- The multi-select count overlay is cleared on the next drag, including a single-item left-click hold and drag.
- Stash short names stay visible on untagged items. The tag-over-name patch now runs only when the item actually has a tag.

### Build and install

- Client output: `BepInEx/plugins/UIFixes/Tyfon.UIFixes.dll`
- Server output: `SPT_Runtime/user/mods/Tyfon.UIFixes.Server/Tyfon.UIFixes.Server.dll`
- Hard client dependencies: `com.sptushonka.core`, `com.bepis.bepinex.configurationmanager`
- Local install path belongs in `Shared.props.user`. Optional Fika compile still looks for `refs/Fika.Core.dll`.

### Known limits

- SPT 5.0 IL2CPP cannot apply Harmony transpilers. Any future change that needs IL rewriting has to be done with prefix/postfix/finalizer patches or a different hook.
- One stash placement edge case can still choose the wrong neighboring cell.
- A few vanilla methods still share native bodies with unrelated methods. Those patches stay on the method that owns the body, or they guard the postfix.
