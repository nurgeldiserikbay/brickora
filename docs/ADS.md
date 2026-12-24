# Ads (Google AdMob)

Brickora shows ads through Google AdMob on Android. Two kinds only, no banners:

- **Video for a star** (rewarded): offered on the level-complete card only when a hint cost a star; watching it gives the star back once.
- **Break between levels** (interstitial): only on the way to the next level, never while building. Rules in `Assets/Brickora/Core/AdPolicy.cs`: none in the first world (12 levels), at least 3 finished levels and 4 minutes apart, not in the first 2 minutes of a session, not within 5 minutes of a rewarded video, at most 5 per session.

## Where things are

| What | File |
|---|---|
| App ID, ad unit IDs, audience, content rating | `Assets/Brickora/Monetization/AdMobIds.cs` |
| AdMob adapter: consent, loading, showing | `Assets/Brickora/Monetization/AdMobAds.cs` |
| When an ad may appear | `Assets/Brickora/Core/AdPolicy.cs`, `Assets/Brickora/Runtime/BrickoraGame.Ads.cs` |
| Plugin | `com.google.ads.mobile` (OpenUPM) in `Packages/manifest.json` |

The adapter starts by itself on Android devices. In the editor and the desktop capture player there are no ads.

On start the game asks Google's User Messaging Platform whether a consent form is needed (EEA, UK and some US states) and shows it. Ads load only once `CanRequestAds()` allows it. Where consent must stay changeable, **Settings > Privacy options** reopens the form.

## Going live

The IDs in `AdMobIds.cs` are Google's public sample IDs. They always show test ads and earn nothing. A release build refuses them, and so does `Tools/Build/check_android_artifact.py`.

1. In AdMob, add the app (Android, `com.thelightcome.brickora`) and create one **Rewarded** and one **Interstitial** ad unit.
2. Put the app ID and both ad unit IDs in `AdMobIds.cs`. The Android build copies the app ID into the plugin settings (`Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset`).
3. In AdMob > Privacy & messaging, create and publish a GDPR consent message (and a US states message if you serve there). Without a published message, no form appears.
4. Decide the target audience in Play Console. If the game is for children under 13, set `ForAudience` to `Child` and `MaxContentRating` to `"G"`, and follow Google Play's Families policy. The default is a general audience with family-friendly (`PG`) ads.
5. Publish `app-ads.txt` on the developer website listed in Play Console.
6. In Play Console, declare **Contains ads**, update Data safety (the AdMob SDK collects the advertising ID, device and usage data), and publish a privacy policy that mentions AdMob.
7. While testing with real IDs, use only test devices (AdMob > Settings > Test devices). Never tap your own live ads.

Official references: https://developers.google.com/admob/unity/quick-start , https://developers.google.com/admob/unity/privacy , https://developers.google.com/admob/unity/test-ads
