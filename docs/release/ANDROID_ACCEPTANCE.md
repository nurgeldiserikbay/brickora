# First Android release acceptance

Status: preparation only. A checked box requires evidence from the actual release candidate, not merely passing hosted core CI.

## Build and artifact
- [ ] Record exact main SHA and clean checkout; confirm Unity 6000.6.8f1 and SDK platform 36.
- [ ] Run project verification, geometry audit and isolated Unity startup smoke.
- [ ] Apply launcher branding; review adaptive icons under round and other launcher masks on Android.
- [ ] Build the development APK (Google test ads); run physical-device smoke and manual game flow, including the consent form, a rewarded video and a break between levels.
- [ ] Put the real AdMob app ID and ad unit IDs in `Assets/Brickora/Monetization/AdMobIds.cs` (see docs/ADS.md); the release build refuses sample IDs.
- [ ] Build signed AAB using locally managed upload key; verify pinned upload certificate, package, version, API target, native 16 KiB ELF and bundle alignment.
- [ ] Generate and inspect device-specific APKs; verify ZIP alignment and actual 16 KiB device behavior.
- [ ] Record SHA-256 of the approved AAB; retain logs without credentials.

## Play and privacy
- [ ] Confirm package ownership, developer identity, category, target countries and audience.
- [ ] Approve title, description and actual screenshots. Check name/trademark availability.
- [ ] Publish verified privacy notice and link it within app and Play listing.
- [ ] Verify dependencies, merged manifest, network behavior and backup settings; complete Data safety, ads, app access, target audience and content rating forms based on actual build.
- [ ] Confirm any account-specific testing requirements in Play Console. If applicable, complete required closed testing before production.
- [ ] Declare "Contains ads"; publish app-ads.txt and the AdMob consent message.
- [ ] Upload only the approved AAB to internal testing; run Play pre-launch report and device testing.
- [ ] Check upgrade from a previous signed test release with the same signing identity; retain saved progress and settings.
- [ ] Resolve release-blocking crashes, UI issues, performance problems and inaccurate disclosures before production submission.

## Ownership
S1: player-facing UI, privacy-link placement, screenshots and navigation. S2: approved visual/audio quality and feature graphic. S3: package/build/signing, SDK audit, device and artifact testing, listing drafts. Publisher: final privacy facts, account declarations, audience decision, signing credentials and publication approval.

References:
- https://support.google.com/googleplay/android-developer/answer/11926878
- https://developer.android.com/guide/practices/page-sizes
- https://support.google.com/googleplay/android-developer/answer/14151465
- https://support.google.com/googleplay/android-developer/answer/9859455

## Local candidate command

Use a clean disposable checkout and isolated OS test account, activated Unity and Android Build Support, and an authorized engineering phone. Close Unity before running:

`powershell -File Tools/Build/Test-AndroidCandidate.ps1 -Serial <device-serial> -IsolatedCheckout`

This first checks that the selected phone is authorized and supports ARM64, then runs startup smoke, development APK build, and physical-device launch smoke sequentially. If adb is not on PATH, the launcher also checks the selected Unity editor's bundled Android SDK. Unlock the phone and accept the USB debugging RSA prompt before starting. It records the starting commit, APK SHA-256 and matched device evidence in a unique Builds/Acceptance folder. It stops on failure. Optional -CaptureScreenshot captures the foreground test phone screen. Review logs before sharing. A successful report is not a release sign-off or proof of clean generated Unity state; inspect local changes afterward and discard the checkout. No signing credentials or upload action are required.
