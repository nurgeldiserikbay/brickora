# Ads (Google AdMob)

Brickora shows ads through Google AdMob on Android. Two kinds only, no banners:

- **Video for a star** (rewarded): offered on the level-complete card only when a hint cost a star; watching it gives the star back once.
- **Break between levels** (interstitial): only on the way to the next level, never while building. Rules in `Assets/Brickora/Core/AdPolicy.cs`: none in the first world (12 levels), at least 3 finished levels and 4 minutes apart, not in the first 2 minutes of a session, not within 5 minutes of a rewarded video, at most 5 per session.
- **Break on the way into a build** (interstitial): in free build, once the player keeps at least two builds, opening a build or making a new one may first show a full-screen ad. At least 90 seconds apart (`SecondsBetweenBuildBreaks`), not within 5 minutes of a rewarded video; it does not use up the 5 level breaks of a session, but the next level break waits its 4 minutes. Never while building.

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

`AdMobIds.cs` holds the real app ID and ad unit IDs (set 2026-12-26). Release builds load live ads. Development builds load Google's sample ad units, which always show test ads and earn nothing, so testing never touches live ads. A release build refuses sample IDs, and so does `Tools/Build/check_android_artifact.py`.

1. Done: in AdMob, add the app (Android, `com.thelightcome.brickora`) and create one **Rewarded** and one **Interstitial** ad unit.
2. Done: put the app ID and both ad unit IDs in `AdMobIds.cs`. The Android build copies the app ID into the plugin settings (`Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset`).
3. In AdMob > Privacy & messaging, create and publish a GDPR consent message (and a US states message if you serve there). Without a published message, no form appears.
4. Decide the target audience in Play Console. If the game is for children under 13, set `ForAudience` to `Child` and `MaxContentRating` to `"G"`, and follow Google Play's Families policy. The default is a general audience with family-friendly (`PG`) ads.
5. Publish `app-ads.txt` on the developer website listed in Play Console.
6. In Play Console, declare **Contains ads**, update Data safety (the AdMob SDK collects the advertising ID, device and usage data), and publish a privacy policy that mentions AdMob.
7. Before trying a release build yourself, register the phone in AdMob > Settings > Test devices. Never tap your own live ads.

Official references: https://developers.google.com/admob/unity/quick-start , https://developers.google.com/admob/unity/privacy , https://developers.google.com/admob/unity/test-ads

## Remove ads (Google Play purchase)

One non-consumable product, `remove_ads`, sold through Google Play Billing with no server of our own. Buying it stops the breaks between levels for good. Videos for a star stay, because the player only gets one by asking for it.

| What | File |
|---|---|
| Google Play adapter (Unity IAP 5, Google Play Billing 9) | `Assets/Brickora/Monetization/PlayStoreRemoveAds.cs` |
| Store interface, the saved purchase, Settings > Ads, the grown-up question | `Assets/Brickora/Runtime/BrickoraGame.Ads.cs` |
| Package | `com.unity.purchasing` 5.6.2 in `Packages/manifest.json` |

How it works:

- At every start the adapter connects to Google Play, fetches the product and reads the account's purchases. If `remove_ads` is owned, the game saves `Brickora.AdsRemoved.v1` on the phone. The purchase is only ever granted, never taken away, so a phone offline still keeps it.
- A purchase is saved first and then confirmed with Google, so a crash in between cannot lose it. Google refunds a purchase that is not confirmed within 3 days.
- **Settings > Ads** shows "Remove ads for (price)" only when Play is reachable, and "Restore purchase" for a new phone or a reinstall. Before Google's payment sheet opens, a grown-up answers a multiplication question; a wrong answer does nothing.
- Slow payment methods (cash, some bank transfers) give no reward until Google reports them paid. The next start, or Restore, picks them up.
- With no Google Play (the editor, the desktop capture player) the Ads section stays hidden.

Play Console steps:

1. **Monetize > Products > In-app products**: create `remove_ads` (one-time product), add a name ("Remove ads"), a description and a price, then activate it. A product can only be created after an APK or AAB with the BILLING permission has been uploaded to a testing track. Unity IAP adds this permission by itself.
2. **Setup > License testing**: add the testers' Google accounts. They can buy without being charged. Install the build from the testing track's link, not by side-loading, or Play will not sell to the app.
3. Test on a phone: buy, see Settings say "Ads are off", reinstall, tap Restore. Then refund the test order in **Order management** and confirm the game keeps working.
4. **Data safety**: declare purchase history (in-app purchases). Unity IAP also sends anonymous usage data to Unity Gaming Services. Check the current Unity IAP data-collection note and declare what it lists.
5. In the listing, Play shows "In-app purchases" by itself once the product is active.

References: https://docs.unity.com/ugs/en-us/manual/iap/manual/overview , https://developer.android.com/google/play/billing/integrate , https://support.google.com/googleplay/android-developer/answer/1153481
