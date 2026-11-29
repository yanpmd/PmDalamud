# 2.0.0.20
- The whole settings UI (General / Categories / Currency / Keybinds) and the category configuration window now use ImGui instead of KamiToolKit native nodes, eliminating the repeated crash when editing categories.
- Settings use Material Design 3 styling: M3 shell, side navigation rail, themed switches/sliders/combos/buttons and an Appearance page (accent color, text/control/spacing/animation scales, compact layout, inline descriptions, icons-only sidebar).
- Changelog and keybinding capture dialogs are now ImGui windows as well.
- Fixed the Currency tab: tomestone IDs are no longer shown as negative numbers, currency names are resolved, and the quick-add buttons now save correctly.
- KamiToolKit is now consumed as a local NuGet package instead of a source project reference.

# 2.0.0.19
- Fixed a crash when editing a newly created category: rebuilding the category list after Add/Edit/Remove now waits until the game's click-event dispatch has unwound.
- Newly created categories are now saved immediately and selected automatically.

# 2.0.0.18
- Fixed a crash while editing categories: selecting a category or changing list rules no longer rebuilds UI nodes inside the game's event dispatch.
- Fixed the hidden vanilla free company chest staying open and blocking input after closing our replacement window.

# 1.0.0.5
- Added the ability to hide/show game categories in the Category Configuration.
- Added the ability to hide/show external/built-in categories in the Category Configuration.
- Fixed a crash that can occur when closing the Changelog window.
- Fixed a crash that could occur opening the housing menu.
- Added a submenu in the filter context menu to quickly hide/show key items/crystals.
- Added utility actions to the filter context menu for refreshing, copying visible items, and printing inventory stats.
- Added visibility toggles for categories, recently looted items, and category item counts in the filter context menu.
- Added stacking toggles to swap stack mode and combine unstackable items in the filter context menu.

# 1.0.0.4
- Unified Category System is now the default system.
- Added Crystal and Key Item support.
- Updated the way large quantities are displayed to be more compact and easier to read.
- Fixed inventory quantities not updating when not moving the full stack.
- Fixed Collectable items being stacked when they shouldn't.
- When listing items at your retainer's Market Board, items that can't be sold on the market are greyed out and locked.
- Fixed a crash when dismissing the last recently-looted item.
- Fixed a crash when closing the inventory window with the recently-looted strip still visible.
- Add option to display bag stats in the server info bar.
- Fix sublabel spacing in item/currency picker.
- Add changelog window to the configuration window.

# 1.0.0.3
- Add options to IPC to access the AetherBags configuration and make changes.
- Add configurable keybinds for focusing search and opening bag windows directly into search.
- Added custom per category multisort options.
- Added an option to hide the fallback misc category label.
- Added sorting options for the user, plugin, game and misc category display order.
- Added options to control the window sizes for the various bag windows.
- Updated KTK that should make opening the bag feel better.
- Added a toggle for frame batching for people who prefer the single hitch.

# 1.0.0.2
- Fix ghost hovers for expanded retainer grid too.
- Now also properly save when closing the configuration window.
- Added a reset button for the custom categories.
- Added an option to merge "unstackable" items.
- Further improved currency editor, also added sorting options.
- Item/currency search slightly improved.

# 1.0.0.1
- Update KTK
- Added a toggle to enable/disable recently looted items section.
- Added an option to highlight recently looted items.
- Improved currency editor.
- Fix compact lookahead overflow.
- Fix item rarity not properly mapping to item quality.
- Fix "ghost hovers" when hovering over items in the retainer inventory with official retainer inventory disabled.
- Fix Recently Looted Items hover "jumping"
- Fix Recently Looted Items quantity text color being wrong.
- The header search bar should now be more centered.
- Added tooltips to explain compact packing options.
- Fixed certain errors in the log.

# 1.0.0.0
- Initial Release