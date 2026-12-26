#if UNITY_ANDROID
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

namespace Brickora.Monetization
{
    // "Remove ads" through Google Play, with no server of our own: a one-time
    // (non-consumable) product. Google keeps the purchase, so the game asks
    // Play at every start and the Restore button brings it to a new phone.
    // Breaks between levels stop; videos for a star stay, as the player only
    // ever asks for those. Unity IAP 5 (Google Play Billing 9) does the work.
    public sealed class PlayStoreRemoveAds : MonoBehaviour, IBrickoraStore
    {
        // The product id to create in Play Console (Monetize > In-app products).
        public const string ProductId="remove_ads";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if(Application.isEditor||BrickoraGame.Store!=null)return;
            var host=new GameObject("Play Store");DontDestroyOnLoad(host);
            BrickoraGame.Store=host.AddComponent<PlayStoreRemoveAds>();
        }

        readonly ConcurrentQueue<Action> inbox=new ConcurrentQueue<Action>();
        PurchasingController controller;string store;Product product;bool connected,buying;
        Action<bool> buyDone,restoreDone;float restoreAt=-1;

        public bool Ready=>connected&&product!=null&&product.availableToPurchase&&!buying;
        public bool Busy=>buying||restoreDone!=null;
        public string Price=>product?.metadata?.localizedPriceString;

        void Post(Action action)=>inbox.Enqueue(action);
        static void Note(string text)=>Debug.Log("Brickora store: "+text);

        async void Start()
        {
            try
            {
                store=UnityIAPServices.GetDefaultStore();controller=new PurchasingController(store);
                // Every event before Connect: a purchase left open may arrive at once.
                controller.OnStoreConnected+=_=>Post(()=>{connected=true;controller.FetchProducts(new List<ProductDefinition>{new ProductDefinition(ProductId,ProductType.NonConsumable)},store);});
                controller.OnStoreDisconnected+=(_,failure)=>Post(()=>{connected=false;Note("not connected: "+failure?.Message);});
                controller.OnProductsFetched+=(_,products)=>Post(()=>{product=products?.FirstOrDefault(p=>p?.definition?.id==ProductId)??product;controller.FetchPurchases(store);});
                controller.OnProductsFetchFailed+=(_,failure)=>Post(()=>Note("product not found: "+failure?.FailureReason));
                controller.OnPurchasesFetched+=(_,orders)=>Post(()=>{if(orders?.ConfirmedOrders!=null&&orders.ConfirmedOrders.Any(Owns))Grant();FinishRestore();});
                controller.OnPurchasesFetchFailed+=(_,failure)=>Post(()=>{Note("purchases not read: "+failure?.Message);FinishRestore();});
                // Paid: the reward is saved first, then Google is told it arrived.
                controller.OnPurchasePending+=(_,order)=>Post(()=>{if(Owns(order))Grant();controller.ConfirmPurchase(order);});
                controller.OnPurchaseConfirmed+=(_,order)=>Post(()=>
                {
                    if(order is FailedOrder failed)Note("not confirmed: "+failed.FailureReason+" "+failed.Details);else if(Owns(order))Grant();
                    FinishBuy(BrickoraGame.AdsRemoved);
                });
                controller.OnPurchaseFailed+=(_,failed)=>Post(()=>
                {
                    Note("purchase failed: "+failed?.FailureReason+" "+failed?.Details);
                    // Bought before (on this account): read it back from Play.
                    if(failed!=null&&failed.FailureReason==PurchaseFailureReason.DuplicateTransaction)controller.FetchPurchases(store);
                    FinishBuy(BrickoraGame.AdsRemoved);
                });
                // Cash and other slow payments: the reward comes when Play says it is paid.
                controller.OnPurchaseDeferred+=(_,deferred)=>Post(()=>{Note("payment pending");FinishBuy(false);});
                await controller.Connect();
            }
            catch(Exception error){Note("store unavailable: "+error.Message);}
        }

        public void BuyRemoveAds(Action<bool> done)
        {
            if(BrickoraGame.AdsRemoved){done?.Invoke(true);return;}
            if(!Ready){done?.Invoke(false);return;}
            buying=true;buyDone=done;
            try{controller.PurchaseProduct(product);}
            catch(Exception error){Note("purchase did not start: "+error.Message);FinishBuy(false);}
        }
        public void Restore(Action<bool> done)
        {
            if(controller==null||!connected){done?.Invoke(BrickoraGame.AdsRemoved);return;}
            restoreDone=done;restoreAt=Time.realtimeSinceStartup;
            try{controller.FetchPurchases(store);}
            catch(Exception error){Note("restore failed: "+error.Message);FinishRestore();}
        }

        static bool Owns(Order order)
        {
            var items=order?.CartOrdered?.Items();
            return items!=null&&items.Any(i=>i?.Product?.definition?.id==ProductId);
        }
        static void Grant(){if(!BrickoraGame.AdsRemoved){BrickoraGame.GrantAdsRemoved();Note("ads removed");}}
        void FinishBuy(bool ok){buying=false;var done=buyDone;buyDone=null;done?.Invoke(ok);}
        void FinishRestore(){var done=restoreDone;restoreDone=null;restoreAt=-1;done?.Invoke(BrickoraGame.AdsRemoved);}

        void Update()
        {
            while(inbox.TryDequeue(out var action))
                try{action();}catch(Exception error){Note("callback failed: "+error.Message);}
            // Play did not answer: the button must not stay busy for ever.
            if(restoreDone!=null&&Time.realtimeSinceStartup-restoreAt>20f)FinishRestore();
        }
        void OnDestroy(){if(ReferenceEquals(BrickoraGame.Store,this))BrickoraGame.Store=null;}
    }
}
#endif
