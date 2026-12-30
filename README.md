# Hero Wars

A portrait, offline mobile tower puzzle game built with Unity **6000.6.0f1**, URP and the Input System.

Tap a guard or swipe right toward its room. Hold to preview a strike and slide left to cancel. Beat a lower number to absorb the guard's power. A tie defeats you. Clear 24 keeps across four chapters, earn gold and gems, and collect six hero skins, three shields and nine weapons. Every hero wears a simulated cloth cape in its own colors.

The game includes a journey selector, first-clear rewards with duplicate protection, first-launch instructions, pause/resume, background interruption handling, independent music/sound preferences, optional haptics, reduced motion, battery saver, local backup saves, daily gifts, randomized earned-currency chests, and saved customization. There are no accounts, ads or in-app purchases.

Use **Surge** once per tower for a 50% boost to one strike, rounded up. The boost expires after that hit. The gold crown marks an optional target and the battle panel shows when to use Surge on it. For example, in the first tower, use Surge on 13, then attack 7 and 29 normally. You leave with 61 power and one crown.

Each keep has five crowns. Clearing a keep pays one gem for each crown above your previous best. A three-crown clear followed by a five-crown clear pays three bonus gems, then two. Journey tracks all 120 crowns. Chests roll the published rarity first and give an unowned item from that tier whenever possible.

Defeat offers an immediate retry or a return to the Hero Center. The optional [rewarded continue hook](Docs/RewardedContinue.md) stays hidden without a ready provider.

## Play

Open `Assets/_Game/Scenes/HeroCenter.unity` and enter Play mode with a portrait Game view. Use Begin adventure to read the rules. Resume keep returns to your checkpoint. A change in starting power starts a fresh attempt. Journey selects unlocked keeps. Home returns from gameplay; Pause provides settings and restart. Mouse drag works in the Editor, and the same pointer flow handles mobile touch.

The authored opening stages live in `Assets/_Game/Data/StarterCampaign.asset`. Later stages are deterministically generated and validated by `CampaignConfig`; all current 24 stages are saved in the asset. The cosmetic catalog is `Assets/_Game/Resources/HeroCenter/Catalog.asset`.

## Mobile release

Android is configured for ARM64/IL2CPP, minimum API 26 and target API 36. iOS uses IL2CPP/Metal, iOS 15+, iPhone and iPad. Both load Startup, Hero Center and the tower scene. Mobile textures use ASTC overrides and retain the source dimensions.

Use `Hero Wars > Release` for settings, Android test APK, Android store bundle and iOS Xcode export. Build outputs stay in the ignored `Builds` directory. Store signing, the publisher's final identity/contact details, native device testing and store submission remain publisher steps; a local Unity build does not establish store approval.

- [Release/build instructions](Docs/MobileRelease.md)
- [Final readiness report](Docs/ReleaseReadiness.md)
- [Store listing copy](Docs/StoreListing.md)
- [Privacy policy text](Docs/Privacy.md)
- [Asset credits](Docs/Credits.md)
- [Hero Center/catalog notes](Docs/HeroCenter.md)
- [UI style](Docs/UIStyle.md)

## Validation

Run **Tower Trials > Verify Surge and Crowns** for the five-crown routes, starter clear, strike history, save migration, reward limits and chest guarantees. **Hero Wars > Release > Verify mobile loop (Play Mode)** plays the first keep at 12 power using taps and swipes.

`Tower Trials > Verify Game Rules` explores all reachable winning states and save round trips across the campaign. Hero Center checks cover cosmetic references, rarity pools, exact transactions, save repair, native cloaks, animation timing and equipment grips. Play-mode checks exercise real pointer events and scene transitions. Tower physics checks cover all three-room orders and an eight-floor collapse. The release commands also verify rewards, backup recovery, pause/settings, background interruption and progression.

Validation reports and screenshots are in `Artifacts`. The checks isolate and restore the player's saves. Source models, textures and fonts are retained; gameplay has no runtime download dependency.
