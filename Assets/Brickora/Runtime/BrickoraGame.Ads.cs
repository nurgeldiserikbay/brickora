using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Brickora.Core;
using UiButton = UnityEngine.UIElements.Button;

namespace Brickora
{
    // Where ads plug in. On Android, Monetization/AdMobAds fills `Ads` at
    // start-up; elsewhere (the editor, the capture player) it stays null, so
    // nothing is offered and nothing is shown. When to show what is decided
    // here and in AdPolicy, never by the ad network.
    public interface IBrickoraAds
    {
        bool RewardReady { get; }
        bool BreakReady { get; }
        // Each callback comes once, on the main thread, also when showing fails.
        void ShowReward(Action<bool> earned);
        void ShowBreak(Action closed);
        // Where the law asks for it (EEA, UK, some US states) the player can
        // change their ad consent again; Settings shows the button then.
        bool PrivacyOptionsRequired { get; }
        void ShowPrivacyOptions();
    }

    // Where the "Remove ads" purchase plugs in. On Android,
    // Monetization/PlayStoreRemoveAds fills `Store`; elsewhere it stays null
    // and Settings shows nothing to buy.
    public interface IBrickoraStore
    {
        bool Ready { get; }            // the product is known and can be bought now
        bool Busy { get; }             // a purchase or restore is on its way
        string Price { get; }          // as the store shows it, or null
        // Each callback comes once, on the main thread: true when ads are off.
        void BuyRemoveAds(Action<bool> done);
        void Restore(Action<bool> done);
    }

    public sealed partial class BrickoraGame
    {
        public static IBrickoraAds Ads;
        public static IBrickoraStore Store;
        const string AdsRemovedKey="Brickora.AdsRemoved.v1";
        static int adsRemoved=-1;
        // Bought once, kept on the phone; Play confirms it again at every start.
        public static bool AdsRemoved=>adsRemoved>=0?adsRemoved==1:(adsRemoved=PlayerPrefs.GetInt(AdsRemovedKey,0)!=0?1:0)==1;
        public static void GrantAdsRemoved(){adsRemoved=1;PlayerPrefs.SetInt(AdsRemovedKey,1);PlayerPrefs.Save();}
        AdPolicy adPolicy;bool adOpen,starOffered;UiButton finishStar,privacyButton;
        AdPolicy Policy=>adPolicy??=new AdPolicy(Time.realtimeSinceStartupAsDouble);

        // Runs `next` at once, or after a full-screen ad when the rules allow one.
        void LevelBreak(Action next)
        {
            if(adOpen)return;
            Policy.AdsRemoved=AdsRemoved;
            // No full-screen ad straight after Google's rating card.
            bool rated=reviewThisResult;reviewThisResult=false;
            if(rated||Ads==null||!completed||!Ads.BreakReady||!Policy.MayShowBreak(level,Time.realtimeSinceStartupAsDouble)){next();return;}
            QuietForAd(true);Ads.ShowBreak(()=>{QuietForAd(false);Policy.BreakShown(Time.realtimeSinceStartupAsDouble);next();});
        }
        bool StarOffer=>Ads!=null&&completed&&!Special&&!adOpen&&Ads.RewardReady&&AdPolicy.MayOfferStar(EarnedStars,starOffered);
        void WatchForStar()
        {
            if(!StarOffer)return;
            QuietForAd(true);int forLevel=level;
            Ads.ShowReward(earned=>
            {
                QuietForAd(false);if(!earned||level!=forLevel)return;
                Policy.RewardWatched(Time.realtimeSinceStartupAsDouble);starOffered=true;
                // Forgive hints until the next star is reached.
                int before=EarnedStars,hints=hintsUsed;while(hints>0&&StarRating.Compute(hints,TargetCount)==before)hints--;
                SetHints(hints);PlayerPrefs.SetInt(StarsKey(level),Mathf.Max(StarsOf(level),EarnedStars));PlayerPrefs.Save();celebrationNotes=before;
            });
        }
        void QuietForAd(bool on){adOpen=on;AudioListener.pause=on;CancelAllPointers();}
        bool PrivacyChoices=>Ads!=null&&Ads.PrivacyOptionsRequired;
        void ShowAdPrivacy(){if(PrivacyChoices&&!adOpen)Ads.ShowPrivacyOptions();}

        // ---------------------------------------------------------------
        // Remove ads: in Settings, behind a question only a grown-up answers
        // ---------------------------------------------------------------
        VisualElement shopBox;Label shopNote;UiButton shopBuy,shopRestore;string shopMessage;
        bool ShopShown=>Store!=null||AdsRemoved;
        void CreateShop(VisualElement list)
        {
            shopBox=new VisualElement();shopBox.style.flexShrink=0;shopBox.style.marginTop=14;list.Add(shopBox);
            var name=ToyLabel("Ads",17,Kit.Ink);name.style.unityTextAlign=TextAnchor.MiddleLeft;name.style.height=24;shopBox.Add(name);
            shopNote=Text("",13,Kit.Soft);shopNote.style.whiteSpace=WhiteSpace.Normal;shopNote.style.overflow=Overflow.Visible;shopNote.style.marginTop=2;shopBox.Add(shopNote);
            shopBuy=Press(shopBox,"Remove ads","Star",()=>AskGrownUp(BuyRemoveAds),Kit.Sun,0,52,26,17);shopBuy.style.marginTop=10;
            shopRestore=Press(shopBox,"Restore purchase","Restart",()=>{if(Store==null||Store.Busy)return;shopMessage="Asking Google Play...";Store.Restore(on=>shopMessage=on?"Ads are off. Thank you!":"No purchase found on this account.");},Kit.Sand,0,44,22,15);shopRestore.style.marginTop=8;
        }
        void BuyRemoveAds()
        {
            if(Store==null||!Store.Ready||adOpen)return;
            shopMessage="Opening Google Play...";Store.BuyRemoveAds(on=>{shopMessage=on?"Ads are off. Thank you!":null;if(on){Voice("fanfare",.4f);if(haptics)HapticFeedback.Snap();}});
        }
        void UpdateShop()
        {
            if(shopBox==null)return;
            shopBox.style.display=ShopShown?DisplayStyle.Flex:DisplayStyle.None;if(!ShopShown)return;
            bool off=AdsRemoved,ready=Store!=null&&Store.Ready&&!Store.Busy;
            string note=off?"Ads are off. Thank you for supporting Brickora!":shopMessage??(Store!=null&&Store.Busy?"Waiting for Google Play...":ready?"One purchase turns off the breaks between levels for good. Videos for a star stay, and only play when you ask.":"The shop opens when Google Play is reachable.");
            if(shopNote.text!=note)shopNote.text=note;
            shopBuy.style.display=off?DisplayStyle.None:DisplayStyle.Flex;shopRestore.style.display=off||Store==null?DisplayStyle.None:DisplayStyle.Flex;
            Usable(shopBuy,ready);Usable(shopRestore,Store!=null&&!Store.Busy);
            Caption(shopBuy,Store?.Price!=null?"Remove ads for "+Store.Price:"Remove ads");
        }

        // A kid taps around; a grown-up answers a sum. Guards the purchase only.
        VisualElement gateOverlay;Label gateQuestion;readonly UiButton[] gateAnswers=new UiButton[3];readonly int[] gateValues=new int[3];int gateRight;Action gateThen;
        void PickGate(int i){gateOverlay.style.display=DisplayStyle.None;var then=gateThen;gateThen=null;if(gateValues[i]==gateRight)then?.Invoke();}
        void AskGrownUp(Action then)
        {
            if(gateOverlay==null)
            {
                gateOverlay=new VisualElement();Fill(gateOverlay,0,0,0,0);gateOverlay.style.backgroundColor=Kit.Shade;gateOverlay.style.alignItems=Align.Center;gateOverlay.style.justifyContent=Justify.Center;homeDocument.rootVisualElement.Add(gateOverlay);
                gateOverlay.RegisterCallback<PointerDownEvent>(e=>e.StopPropagation());gateOverlay.RegisterCallback<PointerUpEvent>(e=>{if(e.target==gateOverlay)gateOverlay.style.display=DisplayStyle.None;});
                var card=new VisualElement();card.style.width=316;Pad(card,24);gateOverlay.Add(card);Sheet(card,Kit.Panel);
                var title=ToyLabel("Ask a grown-up",25,Kit.Ink);title.style.height=34;card.Add(title);
                gateQuestion=Text("",17,Kit.Soft);gateQuestion.style.whiteSpace=WhiteSpace.Normal;gateQuestion.style.marginTop=6;card.Add(gateQuestion);
                var row=HudRow();row.style.marginTop=16;row.style.justifyContent=Justify.SpaceBetween;card.Add(row);
                for(int i=0;i<3;i++){int slot=i;gateAnswers[i]=Press(row,"0",null,()=>PickGate(slot),Kit.Sand,82,54,20,20);}
                var no=Press(card,"Cancel",null,()=>{gateThen=null;gateOverlay.style.display=DisplayStyle.None;},Kit.Cream,0,48,22,17);no.style.marginTop=14;
            }
            gateThen=then;var random=new System.Random();int a=random.Next(6,10),b=random.Next(6,10),right=a*b,place=random.Next(3);gateRight=right;
            gateQuestion.text=$"To continue, tap the answer: what is {a} × {b}?";
            // Near misses (the next or last row of the table), so a guess rarely lands.
            var wrong=new[]{right-a,right+b,right+a,right-b}.Where(x=>x!=right&&x>0).Distinct().OrderBy(_=>random.Next()).Take(2).ToArray();
            for(int i=0,w=0;i<3;i++){gateValues[i]=i==place?right:wrong[w++];Caption(gateAnswers[i],gateValues[i].ToString());}
            gateOverlay.BringToFront();gateOverlay.style.display=DisplayStyle.Flex;
        }
    }
}
