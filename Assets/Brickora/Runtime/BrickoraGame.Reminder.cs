using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Brickora.Core;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Notifications.Android;
#endif

namespace Brickora
{
    // The daily reminder: off until the player says yes. The game asks once,
    // on the way home after the first daily figure, and the switch in
    // Settings changes it any time. Android asks its own question (Android 13
    // and later) only after that yes. Notes are planned again each time the
    // game goes to the background, so they always match the streak.
    public sealed partial class BrickoraGame
    {
        const string ReminderKey="Brickora.Reminder.v1";
        const string ReminderChannel="daily";
        bool reminder,reminderPromptDue;
        // What the last plan would show; the capture tour reads it.
        internal IReadOnlyList<DailyReminder.Note> reminderPlan=new DailyReminder.Note[0];
        bool ReminderAsked=>PlayerPrefs.GetInt(ReminderKey+".Asked",0)!=0;

        void LoadReminder(){reminder=PlayerPrefs.GetInt(ReminderKey,0)!=0;}
        void SaveReminder(){PlayerPrefs.SetInt(ReminderKey,reminder?1:0);PlayerPrefs.Save();}

        void ToggleReminder()
        {
            if(reminder){reminder=false;SaveReminder();PlanReminders();return;}
            TurnReminderOn();
        }
        void TurnReminderOn()
        {
            PlayerPrefs.SetInt(ReminderKey+".Asked",1);reminder=true;SaveReminder();
#if UNITY_ANDROID && !UNITY_EDITOR
            StartCoroutine(AskAndroid());
#else
            PlanReminders();
#endif
        }

        // Once, after the first daily figure, when the home screen is quiet.
        void OfferReminder()
        {
            if(!reminderPromptDue||reminder||ReminderAsked){reminderPromptDue=false;return;}
            if(!homeOpen||libraryOpen||sceneOpen||adOpen||ConfirmOpen||NameOpen||settingsOpen||helpOpen)return;
            reminderPromptDue=false;PlayerPrefs.SetInt(ReminderKey+".Asked",1);PlayerPrefs.Save();
            Confirm("Daily reminder","A short note in the evening when a new figure is ready. You can turn it off in Settings.","Remind me",TurnReminderOn,"Not now",false);
        }

        void PlanReminders()
        {
            var plan=reminder&&DailyReady?DailyReminder.Plan(Today,PlayerPrefs.GetInt(DailyKey+"Done",int.MinValue),PlayerPrefs.GetInt(DailyKey+"Streak",0)):new DailyReminder.Note[0];
            reminderPlan=plan;
#if UNITY_ANDROID && !UNITY_EDITOR
            // A player who never turned it on never wakes the notifications.
            if(!reminder&&!ReminderAsked)return;
            try
            {
                AndroidNotificationCenter.CancelAllScheduledNotifications();
                if(plan.Count==0||AndroidNotificationCenter.UserPermissionToPost!=PermissionStatus.Allowed)return;
                AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(ReminderChannel,"Daily figure","A note when a new daily figure is ready",Importance.Default));
                foreach(var note in plan)
                {
                    var n=new AndroidNotification(note.Title,note.Text,note.At){SmallIcon="brickora_notify",ShowTimestamp=false};
                    AndroidNotificationCenter.SendNotification(n,ReminderChannel);
                }
            }
            catch(System.Exception error){Debug.LogWarning("Brickora reminder not scheduled: "+error.Message);}
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        IEnumerator AskAndroid()
        {
            PermissionStatus status;
            try{status=AndroidNotificationCenter.UserPermissionToPost;}catch(System.Exception error){Debug.LogWarning("Brickora reminder: "+error.Message);reminder=false;SaveReminder();yield break;}
            if(status==PermissionStatus.NotificationsBlockedForApp)
            {
                // Turned off for the game in the phone's settings: open them.
                reminder=false;SaveReminder();
                try{AndroidNotificationCenter.OpenNotificationSettings();}catch(System.Exception){}
                yield break;
            }
            if(status!=PermissionStatus.Allowed)
            {
                var request=new PermissionRequest();
                float until=Time.unscaledTime+120;
                while(request.Status==PermissionStatus.RequestPending&&Time.unscaledTime<until)yield return null;
                status=request.Status;
            }
            if(status!=PermissionStatus.Allowed){reminder=false;SaveReminder();}
            PlanReminders();
        }
#endif
    }
}
