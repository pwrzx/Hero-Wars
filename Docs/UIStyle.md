# In-game UI

The battle uses the Dawn Valley painting. The backdrop shader grades it for each chapter, with matching tower trim and ambient particles. Limestone arches mark occupied rooms, and the hero starts on a blue-bannered balcony. Blue and red badges distinguish hero and enemy power.

Germania One sets keep names and result headings. Oswald Regular sets instructions, and Oswald SemiBold sets action labels and tabular power numerals. On the 1080Ã—1920 reference canvas, the keep name fits at up to 54 units and power badges at up to 44 units.

The stage pennon leaves room for Home and Pause at the top of the playfield. A shield marks the route back to the Hero Center. Nine-sliced 300Mind sprites form gold primary buttons, teal beveled controls and quieter inventory tiles. Hover and keyboard selection brighten the edge. Pressing a button darkens its face and lowers the label.

The sprites and static font atlases ship with the game. Combat badges and gesture icons use uGUI geometry.

Safe areas must be bounded by the current viewport, including transient stale simulator/orientation bounds. Tablet content is centered at a maximum 1120 reference units; the surrounding art fills the screen. Inventory has a visible scroll thumb and readable, autosizing chest odds. Power badges expand for exact values, using invariant number formatting instead of rounding combat-critical power. Reduced motion disables camera shake and scales on modal/reward reveals; battery saver targets 30 fps instead of 60.

The combat panel pairs the current crown order with the Surge button. A dark tab on the target carries the same drawn crown. Only the active tower shows numbers. When Surge is armed, green marks a winning attack. A hold shows the outcome in text, including the permanent power gain or a warning if the strike would leave the tower blocked.

The result card shows one crown for each successful order on a clear. On defeat, Retry keep and Main menu remain available offline. A ready rewarded-ad provider can replace Retry with its continue action. The dimming layer fills the viewport while the controls stay inside the safe area.
