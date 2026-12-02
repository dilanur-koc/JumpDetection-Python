using UnityEngine;
using Type = PrototypeLevels.HazardType;

// Engel mantığı: görsel üretmez, girdi üretmez. Yalnız turun fizik saatini kullanır.
public sealed class NeonHazard : MonoBehaviour
{
    public PrototypeLevels.Hazard Definition { get; private set; }
    public Collider2D Shape { get; private set; }
    public bool GateClosed { get; private set; }
    public bool Warning { get; private set; }
    public bool Collapsed { get; private set; }
    public bool PadUsed { get; private set; }
    private SpriteRenderer art;
    private Vector3 artOrigin, artScale;
    private float currentElapsed, bounceAt = -100;
    public SpriteRenderer Art
    {
        get=>art;
        set { art=value; if(art!=null) { artOrigin=art.transform.localPosition; artScale=art.transform.localScale; } }
    }
    private Vector3 origin;
    private float landedAt = -1;
    public void Initialize(PrototypeLevels.Hazard definition, Collider2D shape)
    { Definition=definition; Shape=shape; origin=transform.position; ResetState(); }
    public void ResetState()
    {
        transform.position=origin; landedAt=-1; Collapsed=PadUsed=Warning=false;
        currentElapsed=0; bounceAt=-100;
        GateClosed=false;
        if(Shape!=null) Shape.enabled=true;
        if(Art!=null) { Art.gameObject.SetActive(true); Art.color=Color.white; Art.transform.localRotation=Quaternion.identity; Art.transform.localPosition=artOrigin; Art.transform.localScale=artScale; }
        Tick(0,null);
    }
    public void Tick(float elapsed, Collider2D player)
    {
        var d=Definition;
        currentElapsed=elapsed;
        float period=Mathf.Max(.1f,d.Period);
        float phase=Mathf.Repeat(elapsed+d.Phase,period);
        if(d.Type==Type.PulseGate)
        {
            GateClosed=phase>=period*.5f;
            Warning=!GateClosed && phase>=period*.5f-.4f;
            if(Shape!=null) Shape.enabled=GateClosed;
            if(Art!=null) Art.color=new Color(1,1,1,GateClosed ? 1 : Warning ? (.3f+.6f*Mathf.Abs(Mathf.Sin(phase*24))) : .07f);
        }
        if(d.Type==Type.MovingBlock)
            transform.position=origin+Vector3.right*(Mathf.PingPong(phase/period*4*d.Range,2*d.Range)-d.Range);
        if(d.Type==Type.Drone)
            transform.position=origin+Vector3.up*(Mathf.Sin(phase/period*Mathf.PI*2)*d.Range);
        if(d.Type==Type.SawRoller && Art!=null) Art.transform.localRotation=Quaternion.Euler(0,0,-elapsed*150);
        if(d.Type==Type.CrumbleTile && !Collapsed)
        {
            if(player!=null && Shape.IsTouching(player) && Mathf.Abs(player.bounds.min.y-d.SurfaceY)<.12f
                && player.bounds.max.x>Shape.bounds.min.x && player.bounds.min.x<Shape.bounds.max.x && landedAt<0) landedAt=elapsed;
            Warning=landedAt>=0;
            if(landedAt>=0 && elapsed-landedAt>=period)
            {
                Collapsed=true; Shape.enabled=false;
                if(Art!=null) Art.gameObject.SetActive(false);
            }
            else if(Warning && Art!=null)
            {
                float age=elapsed-landedAt;
                Art.color=Color.Lerp(Color.white,new Color(1,.35f,.45f),Mathf.PingPong(age*8,1));
                // Yalnız görsel titrer; fizik yüzeyi sabit kalır.
                float shake=Mathf.Lerp(.008f,.02f,Mathf.Clamp01(age/period));
                Art.transform.localPosition=artOrigin+new Vector3(Mathf.Sin(age*61)*shake/d.Width,Mathf.Cos(age*53)*shake/d.Height,0);
            }
        }
        if(d.Type==Type.BouncePad && Art!=null)
        {
            float age=elapsed-bounceAt;
            float pulse=age>=0 && age<.24f ? Mathf.Sin(age/.24f*Mathf.PI) : 0;
            Art.transform.localScale=Vector3.Scale(artScale,new Vector3(1+.12f*pulse,1-.35f*pulse,1));
        }
    }
    public bool Touches(Collider2D player)
    {
        if(Shape==null || !Shape.enabled) return false;
        return Shape.IsTouching(player) || Shape.Distance(player).isOverlapped;
    }
    public string Hit(Collider2D player)
    {
        if(!Touches(player)) return null;
        return Definition.Type switch {
            Type.Block => "Obstacle hit",
            Type.Spikes => "Spiked",
            Type.LaserFence => "Laser hit",
            Type.PulseGate => GateClosed ? "Gate closed" : null,
            Type.MovingBlock => "Crushed",
            Type.Drone => "Drone hit",
            Type.SawRoller => "Sawed",
            _ => null
        };
    }
    public bool TryBounce(Collider2D player, bool grounded, float verticalSpeed)
    {
        if(Definition.Type!=Type.BouncePad || PadUsed || !grounded || verticalSpeed>.05f) return false;
        Bounds b=player.bounds;
        if(b.max.x<Definition.X-Definition.Width/2 || b.min.x>Definition.X+Definition.Width/2
            || Mathf.Abs(b.min.y-Definition.SurfaceY)>.16f) return false;
        PadUsed=true; bounceAt=currentElapsed; return true;
    }
    public string FallCause(Collider2D player)
    {
        var d=Definition;
        if(!d.CutsRoof || (d.Type==Type.CrumbleTile && !Collapsed)) return null;
        if(player.bounds.min.y>=d.SurfaceY-.16f || player.bounds.center.x<d.X-d.Width/2-.3f
            || player.bounds.center.x>d.X+d.Width/2+.3f) return null;
        return d.Type==Type.Gap ? "Fell into gap" : "Floor collapsed";
    }
}
