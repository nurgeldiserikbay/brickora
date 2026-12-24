# Isolated AdMob engineering test (not a release)

Superseded: the game now includes Google Mobile Ads itself; see [ADS.md](ADS.md). What follows describes the older stand-alone probe. Do not publish its test APK. No account, real ad unit or paid service is needed for sample ads. Use an adult-owned engineering device; this is not a child-directed production implementation.

1. Create a disposable local checkout of main. Open it in the pinned Unity 6000.6.8f1 editor with Android Build Support.
2. Import the official Google Mobile Ads Unity plugin from its GitHub releases. Use the official .unitypackage distribution and record its exact version in the test report. Resolve Android dependencies using the plugin instructions.
3. In Assets > Google Mobile Ads > Settings (or the corresponding settings menu of the installed version), set the Android app ID to Google's sample: `ca-app-pub-3940256099942544~3347511713`. No production app ID or mediation. The build checks the settings asset and fails closed for an unexpected ID or unsupported layout.
4. Select Android and add `BRICKORA_ADMOB_TEST` in Player Settings > Scripting Define Symbols. Wait for script compilation. If the SDK API does not match, report the exact compiler error and plugin version; do not modify the shared release dependencies.
5. Run **Brickora > Developer > Build isolated AdMob test APK**. It builds only a separate generated test scene with package `com.thelightcome.brickora.admobtest`. Output: `Builds/AdMobSandbox/Brickora-admob-test.apk`. It does not overwrite the game package or award game items. No ads are requested on launch by the probe. The SDK itself may have startup components.
6. On the test device: cold start, tap Request, wait for Ready or Failed, tap Show, close before reward, repeat through reward, check offline failure, retry, pause/resume, privacy options when required, and exit during a pending load. Confirm Google's test creative, not a real ad. Record outcomes and SDK errors without device identifiers. The test uses Google's Android rewarded sample unit `ca-app-pub-3940256099942544/5224354917`.
7. Sample app consent may be NotRequired or fail without an eligible published message. This does not certify regional consent flows. A later dedicated account-side test and audience review are needed before production ads.
8. Delete the disposable checkout when done. Keep ordinary game builds SDK-free; the sandbox symbol blocks game builds and the release artifact validator checks known Ads manifest markers.

Status: source integration prepared; not compiled against an installed Google Mobile Ads SDK, not built or run on Android. Production monetization and reward economy are not enabled. Before adding advertising, review target age groups, consent requirements, SDK eligibility for any child-directed audience, privacy disclosures and data safety for all release tracks.

Official references:
- https://developers.google.com/admob/unity/quick-start
- https://developers.google.com/admob/unity/test-ads
- https://developers.google.com/admob/unity/privacy
- https://developers.google.com/admob/unity/rewarded
- https://github.com/googleads/googleads-mobile-unity/releases
