using UnityEngine;

// Yazılar ve ekran efektleri sabit havuzda tutulur. Geçiş başına GameObject yaratılmaz.
public sealed class NeonRunFeedback
{
    private struct Popup { public Vector2 position; public float began; public string text; }
    private readonly Popup[] popups=new Popup[12];
    private int next;
    private float comboAt=-100, lostAt=-100, hitAt=-100;
    private GUIStyle popupStyle, bannerStyle;
    public int ActivePopups
    {
        get { int n=0; foreach(var p in popups) if(p.text!=null && Time.unscaledTime-p.began<.6f) n++; return n; }
    }
    public bool ComboVisible => Time.unscaledTime-comboAt<.85f;
    public bool LostVisible => Time.unscaledTime-lostAt<.65f;
    public void Pass(int points,int multiplier,Vector2 player)
    {
        popups[next]=new Popup { position=player+Vector2.up*1.05f, began=Time.unscaledTime,
            text=multiplier>1 ? "+"+points+" x"+multiplier : "+"+points };
        next=(next+1)%popups.Length;
    }
    public void Combo() => comboAt=Time.unscaledTime;
    public void Hit(int multiplier)
    { hitAt=Time.unscaledTime; comboAt=-100; if(multiplier>=2) lostAt=Time.unscaledTime; }
    public void Reset()
    { System.Array.Clear(popups,0,popups.Length); next=0; comboAt=lostAt=hitAt=-100; }
    public Vector3 CameraOffset
    {
        get
        {
            float age=Time.unscaledTime-comboAt;
            if(age<0 || age>=.14f) return Vector3.zero;
            float strength=.035f*(1-age/.14f);
            return new Vector3(Mathf.Sin(age*161),Mathf.Cos(age*137),0)*strength;
        }
    }
    public void Draw(Camera camera,float width,float height,GUIStyle source)
    {
        if(popupStyle==null)
        {
            popupStyle=new GUIStyle(source) { alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold };
            bannerStyle=new GUIStyle(popupStyle) { fontSize=28 };
        }
        Color previous=GUI.color;
        try
        {
            foreach(var p in popups)
            {
                float age=(Time.unscaledTime-p.began)/.6f;
                if(p.text==null || age<0 || age>=1) continue;
                Vector3 point=camera.WorldToViewportPoint(p.position+Vector2.up*(age*.7f));
                popupStyle.fontSize=Mathf.RoundToInt(23+5*Mathf.Sin(age*Mathf.PI));
                GUI.color=new Color(.2f,1,1,1-age*age);
                GUI.Label(new Rect(point.x*width-100,(1-point.y)*height-22,200,44),p.text,popupStyle);
            }
            float comboAge=Time.unscaledTime-comboAt;
            if(comboAge>=0 && comboAge<.85f)
            {
                GUI.color=new Color(.4f,1,1,Mathf.Clamp01((.85f-comboAge)/.25f));
                GUI.Label(new Rect(width/2-240,124,480,48),"COMBO CLEAR +500",bannerStyle);
            }
            float lostAge=Time.unscaledTime-lostAt;
            if(lostAge>=0 && lostAge<.65f)
            {
                GUI.color=new Color(1,.3f,.45f,1-lostAge/.65f);
                GUI.Label(new Rect(width/2-210,180,420,44),"COMBO LOST",bannerStyle);
            }
            float flash=Mathf.Clamp01(1-(Time.unscaledTime-hitAt)/.18f)*.13f;
            GUI.color=new Color(1,.12f,.22f,flash);
            GUI.DrawTexture(new Rect(0,0,width,height),Texture2D.whiteTexture);
            float edge=Mathf.Clamp01(1-comboAge/.25f)*.12f;
            GUI.color=new Color(.15f,1,1,edge);
            GUI.DrawTexture(new Rect(0,0,width,8),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0,height-8,width,8),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0,8,8,height-16),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(width-8,8,8,height-16),Texture2D.whiteTexture);
        }
        finally { GUI.color=previous; }
    }
}
