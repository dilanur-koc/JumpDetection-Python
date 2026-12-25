using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// Geçiş sınırları/iniş kararları: gerçek bölüm tanımları; donanım veya gerçek hesap yazımı yok.
public static class ObstaclePassChecks
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    private static void Check(bool ok,string message)
    { if(!ok) throw new Exception("PASS CHECK FAILED: "+message); Debug.Log("PASS CHECK: "+message); }
    public static void Verify(JumpPrototype game)
    {
        game.ReturnToLobby(); game.SelectLevel(1);
        var hazards=(List<NeonHazard>)typeof(JumpPrototype).GetField("hazards",Flags).GetValue(game);
        var tracker=new ObstaclePassTracker(hazards,PrototypeLevels.Get(1).Combos);
        int events=0,comboEvents=0,applied=game.JumpCount;
        Action<ObstaclePassTracker.Notice> notice=n=>{if(n.Combo) comboEvents++; else events++;};
        Bounds At(float x,float foot=-2) => new Bounds(new Vector3(x,foot+.4f,0),new Vector3(.8f,.8f,0));
        tracker.Observe(At(5.9f),true,notice);
        Check(events==0,"whole player must pass the right edge");
        tracker.Observe(At(6.2f),true,notice);
        Check(events==1 && tracker.Bonus==100 && tracker.Multiplier==1,"first crossing awards 100 at x1");
        tracker.Observe(At(6.2f),true,notice); tracker.Observe(At(0),true,notice); tracker.Observe(At(6.2f),true,notice);
        Check(events==1,"repeated observation or backtracking cannot award twice");
        tracker.Observe(At(15),true,notice);
        Check(tracker.Bonus==800 && comboEvents==1 && tracker.Multiplier==2,"second crossing awards 200 and one combo bonus");
        int before=tracker.Bonus; tracker.Observe(At(23),true,notice);
        Check(tracker.Bonus==before && events==2,"bounce pad has no pass or combo points");
        tracker.Observe(At(52),true,notice); tracker.Observe(At(52),true,notice);
        Check(events==5 && comboEvents==2 && tracker.Bonus==2500,"extended final combo waits for its exit roofs");
        tracker.Observe(At(80),true,notice); tracker.Observe(At(80),true,notice);
        Check(events==7 && comboEvents==3 && tracker.Bonus==4000,"every hazard/combo is awarded exactly once");
        Check(tracker.Multiplier==5 && game.JumpCount==applied,"multiplier caps at five without changing Applied");
        Check(tracker.LoseStreak()==5 && tracker.Multiplier==0 && tracker.Bonus==4000,"collision resets multiplier and retains earned bonus");
        tracker.Reset();
        Check(tracker.Bonus==0 && tracker.PassedCount==0 && tracker.ComboCount==0 && tracker.Multiplier==0,"retry resets all scoring state");
        tracker.Observe(At(6.2f),true,notice); Check(tracker.Bonus==100,"retry permits a fresh first crossing");

        game.ReturnToLobby(); game.SelectLevel(3);
        // Bölümleri açmak için yalnız Guest oturum belleği kullanılır.
        if(game.LevelNumber!=3)
        {
            var account=(GameAccountClient)typeof(JumpPrototype).GetField("account",Flags).GetValue(game);
            for(int n=1;n<3;n++) account.SaveRound(n,1000,0,"simulator",true);
            game.SelectLevel(3);
        }
        hazards=(List<NeonHazard>)typeof(JumpPrototype).GetField("hazards",Flags).GetValue(game);
        tracker=new ObstaclePassTracker(hazards,PrototypeLevels.Get(3).Combos);
        int tile=hazards.FindIndex(h=>h.Definition.Type==PrototypeLevels.HazardType.CrumbleTile);
        int gap=hazards.FindIndex(h=>h.Definition.Type==PrototypeLevels.HazardType.Gap);
        tracker.Observe(At(36.1f),true,notice);
        Check(!tracker.HasPassed(tile),"standing on the next crumble tile is not a safe bridge landing");
        tracker.Observe(At(41),false,notice);
        Check(!tracker.HasPassed(tile) && !tracker.HasPassed(gap),"airborne crossing defers tile/gap awards");
        tracker.Observe(At(41),true,notice);
        Check(tracker.HasPassed(tile) && tracker.HasPassed(gap),"safe landing releases bridge and gap awards");

        var feedback=new NeonRunFeedback();
        int objects=UnityEngine.Object.FindObjectsByType<Transform>().Length;
        for(int n=0;n<200;n++) feedback.Pass(500,5,Vector2.zero);
        Check(feedback.ActivePopups<=12 && UnityEngine.Object.FindObjectsByType<Transform>().Length==objects,"popup pool remains bounded without new GameObjects");
        feedback.Combo(); feedback.Hit(1); Check(!feedback.LostVisible,"x1 collision does not show COMBO LOST");
        feedback.Hit(2); Check(feedback.LostVisible && !feedback.ComboVisible,"x2 collision shows COMBO LOST and clears the success banner");
        feedback.Reset(); Check(!feedback.LostVisible && !feedback.ComboVisible && feedback.ActivePopups==0 && feedback.CameraOffset==Vector3.zero,"retry clears popup/banner/shake state");
        game.ReturnToLobby(); game.SelectLevel(1);
    }
}
