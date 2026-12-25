using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Efekt sunum görüntüleri: kontrollü olaylarla sahnelenir; gerçek radar/kamera testi değildir.
public static class BonusFeedbackPreviews
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    private static JumpPrototype game;
    private static int frame,shot,phase;
    private static string path;
    private static bool exitOnly;
    private static readonly string[] Names={"pass-100","pass-x3-trail","combo-clear","combo-lost","bounce"};
    private static string Output=>Path.Combine(Application.temporaryCachePath,"NeonBonusPreviews");
    private static object Get(object target,string name)=>target.GetType().GetField(name,Flags).GetValue(target);
    private static void Set(object target,string name,object value)=>target.GetType().GetField(name,Flags).SetValue(target,value);
    public static void Run()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Isolated batch project only.");
        EditorSettings.enterPlayModeOptionsEnabled=true;
        EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        new GameObject("Bonus feedback previews").AddComponent<JumpPrototype>();
        typeof(PrototypeLevelChecks).GetMethod("SetViewSize",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{1280,720});
        shot=phase=0; exitOnly=false; EditorApplication.update+=Tick; EditorApplication.isPlaying=true;
    }
    public static void RunExitRoofs() { Run(); exitOnly=true; }
    private static void Tick()
    {
        try
        {
            if(!EditorApplication.isPlaying || Time.frameCount<12) return;
            if(game==null)
            {
                game=UnityEngine.Object.FindAnyObjectByType<JumpPrototype>();
                game.enabled=false;
                var account=(GameAccountClient)Get(game,"account"); account.StartGuestSession();
                Set(game,"hadSession",true); game.ReturnToLobby(); game.SelectLevel(1);
                Directory.CreateDirectory(Output); frame=Time.frameCount; phase=0;
            }
            if(phase==0 && Time.frameCount>frame+4)
            {
                game.RetryRun(); Set(game,"runStartsAt",Time.time-1); Set(game,"waitingForInput",false);
                var ui=UnityEngine.Object.FindAnyObjectByType<PrototypeInterface>(); ui.enabled=true;
                Set(ui,"hadSession",true); var page=typeof(PrototypeInterface).GetField("page",Flags);
                page.SetValue(ui,Enum.Parse(page.FieldType,"Run"));
                var body=(Rigidbody2D)Get(game,"player"); body.simulated=false;
                body.interpolation=RigidbodyInterpolation2D.None; body.position=new Vector2(6.2f,-1.59f); body.transform.position=body.position;
                var camera=(Camera)Get(game,"gameCamera"); camera.transform.position=new Vector3(8,0,-10); camera.orthographicSize=5.2f;
                if(exitOnly) { body.position=new Vector2(63.8f,-.79f); body.transform.position=body.position; camera.transform.position=new Vector3(64,0,-10); }
                var stage=(NeonStage)Get(game,"stage");
                var feedback=(NeonRunFeedback)Get(game,"feedback");
                var tracker=(ObstaclePassTracker)Get(game,"passes");
                var announce=(Action<ObstaclePassTracker.Notice>)Get(game,"passNotice");
                feedback.Reset();
                Bounds At(float x)=>new Bounds(new Vector3(x,-1.6f,0),new Vector3(.8f,.8f,0));
                if(shot==0 && !exitOnly) tracker.Observe(At(6.2f),true,announce);
                if(shot==1)
                {
                    tracker.Observe(At(31),true,announce); feedback.Reset(); stage.ResetEffects();
                    Notice(game,new ObstaclePassTracker.Notice(0,300,3,false,new Vector2(5,-1.6f)));
                    var trail=(TrailRenderer)Get(stage,"trail");
                    for(int n=0;n<12;n++) trail.AddPosition(new Vector3(4.8f+n*.127f,-1.59f,0));
                }
                if(shot==2) { tracker.Observe(At(15),true,announce); feedback.Reset(); feedback.Combo(); }
                if(shot==3)
                { tracker.Observe(At(15),true,announce); feedback.Reset(); feedback.Hit(tracker.LoseStreak()); stage.SetStreak(0); game.Sound.EndRun(false); }
                if(shot==4) { stage.EmitBounce(body.position); game.Sound.PlayBounce(); }
                game.SetWorldVisible(true);
                path=Path.Combine(Output,(exitOnly ? "exit-roofs" : Names[shot])+".png");
                ScreenCapture.CaptureScreenshot(path); frame=Time.frameCount; phase=1;
            }
            else if(phase==1 && Time.frameCount>frame+2 && File.Exists(path))
            {
                Debug.Log("BONUS PREVIEW: "+path); shot++;
                if(shot==(exitOnly ? 1 : Names.Length))
                { Debug.Log("BONUS PREVIEWS COMPLETE"); EditorApplication.update-=Tick; EditorApplication.Exit(0); return; }
                game.ReturnToLobby(); frame=Time.frameCount; phase=0;
            }
        }
        catch(Exception error) { Debug.LogException(error); EditorApplication.update-=Tick; EditorApplication.Exit(1); }
    }
    private static void Notice(JumpPrototype owner,ObstaclePassTracker.Notice notice)
        => typeof(JumpPrototype).GetMethod("HandlePass",Flags).Invoke(owner,new object[]{notice});
}
