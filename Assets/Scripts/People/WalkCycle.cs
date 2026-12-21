using UnityEngine;

/// <summary>
/// Draws a person (guest, worker) from its transform: the legs follow the distance really covered on the island's
/// ground, the body turns smoothly, a stopped person finishes the step, then breathes and now and then makes a small
/// gesture. Moving the person belongs to the guest / worker logic; this only animates the body sprite and its shadow.
/// </summary>
[DefaultExecutionOrder(100)]   // after GuestWavePresentation has placed the body for this frame
public class WalkCycle : MonoBehaviour
{
    [Tooltip("Telo (SpriteRenderer na vrstve Default).")]
    public SpriteRenderer body;
    [Tooltip("Tieň (SpriteRenderer na vrstve Ground).")]
    public SpriteRenderer shadow;
    [Tooltip("Vzhľady; každá postavička dostane náhodne jeden.")]
    public PersonLook[] looks;
    [Tooltip("Pod touto rýchlosťou (políčka za sekundu) postavička stojí.")]
    public float minSpeed = 0.05f;
    [Tooltip("Otáčanie (stupne za sekundu).")]
    public float turnSpeed = 420f;
    [Tooltip("Prestávka medzi gestami pri státí (sekundy, od - do).")]
    public Vector2 gesturePause = new(3f, 9f);

    // Finishing the step after a stop, in walk cycles a second.
    const float SettleRate = 1.5f;
    const float FadeTime = 0.22f;
    // A direction changes only this far past its edge, so a heading on the edge doesn't flicker.
    const float HysteresisDegrees = 4f;

    PersonLook look;
    Vector3 lastRoot, lastBody;
    float heading, targetHeading;
    float phase;                 // walk cycles, 0..1
    float idleTime, idleRate = 1f, pause;
    int gesture = -1, lastGesture = -1;
    float gestureTime;
    int walkDirection, idleDirection;
    float visibility = 1f, targetVisibility = 1f;

    /// <summary>True while the person is moving (walk cycle playing).</summary>
    public bool IsWalking { get; private set; }
    public PersonLook Look => look;

    void Awake()
    {
        if (look == null && looks != null && looks.Length > 0) SetLook(looks[Random.Range(0, looks.Length)]);
        idleRate = Random.Range(0.85f, 1.15f);
        idleTime = Random.value * 10f;
        pause = Random.Range(0.5f, gesturePause.y);
    }

    void OnEnable()
    {
        lastRoot = transform.position;
        lastBody = BodyPosition;
        Show();
    }

    public void SetLook(PersonLook value)
    {
        look = value;
        gesture = lastGesture = -1;
        Show();
    }

    /// <summary>Turns a standing person towards a direction on screen (e.g. the building it waits at).</summary>
    public void Face(Vector2 screenDirection) => targetHeading = Heading(GuestAgent.ToGround(screenDirection));

    /// <summary>Fades the person out (it went in somewhere) or back in.</summary>
    public void SetVisible(bool visible, bool instantly = false)
    {
        targetVisibility = visible ? 1f : 0f;
        if (instantly) visibility = targetVisibility;
        ApplyVisibility();
    }

    Vector3 BodyPosition => body ? body.transform.position : transform.position;

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        Vector2 step = GuestAgent.ToGround(transform.position - lastRoot);
        float walked = GuestAgent.ToGround(BodyPosition - lastBody).magnitude;
        lastRoot = transform.position;
        lastBody = BodyPosition;
        if (dt <= 0f || look == null) return;

        if (visibility != targetVisibility)
        {
            visibility = Mathf.MoveTowards(visibility, targetVisibility, dt / FadeTime);
            ApplyVisibility();
        }

        IsWalking = step.magnitude > minSpeed * dt;
        // Two people standing on one spot are moved apart (only their bodies): a small side step, not a slide.
        bool sideStep = !IsWalking && walked > minSpeed * dt && walked < 1f;
        if (IsWalking) targetHeading = Heading(step);
        if (IsWalking || sideStep)
        {
            if (walked < 1f) phase = Mathf.Repeat(phase + walked / look.stride, 1f);   // more = placed there, not walked
            gesture = -1;
        }
        heading = Mathf.MoveTowardsAngle(heading, targetHeading, turnSpeed * dt);
        if (!IsWalking && !sideStep && !Settle(dt)) Stand(dt);
        Show();
    }

    /// <summary>The legs of a stopped person still come together. False once they are.</summary>
    bool Settle(float dt)
    {
        float toFeetTogether = Mathf.Repeat(-phase, 0.5f);
        if (toFeetTogether < 0.001f) return false;
        phase = Mathf.Repeat(phase + Mathf.Min(toFeetTogether, SettleRate * dt), 1f);
        if (Mathf.Repeat(-phase, 0.5f) < 0.001f)
        {
            phase = 0f;
            idleTime = 0f;
        }
        return true;
    }

    void Stand(float dt)
    {
        if (gesture >= 0)
        {
            var clip = look.gestures[gesture];
            gestureTime += dt * clip.framesPerSecond;
            if (gestureTime < clip.Length) return;
            gesture = -1;
            idleTime = 0f;
            pause = Random.Range(gesturePause.x, gesturePause.y);
            return;
        }
        float cycle = look.idle.Length / Mathf.Max(0.1f, look.idle.framesPerSecond * idleRate);
        float before = idleTime;
        idleTime += dt;
        pause -= dt;
        // Gestures start from the first standing frame, so the body never jumps.
        if (pause > 0f || (int)(before / cycle) == (int)(idleTime / cycle)) return;
        int count = look.gestures != null ? look.gestures.Length : 0;
        if (count == 0) return;
        gesture = Random.Range(0, count);
        if (gesture == lastGesture) gesture = (gesture + 1) % count;
        lastGesture = gesture;
        gestureTime = 0f;
    }

    void Show()
    {
        if (look == null) return;
        PersonLook.Clip clip;
        int direction, step;
        if (IsWalking || Mathf.Repeat(-phase, 0.5f) > 0.001f)
        {
            clip = look.walk;
            direction = walkDirection = Direction(walkDirection, clip.directions);
            step = (int)(phase * clip.Length);
        }
        else
        {
            clip = gesture >= 0 ? look.gestures[gesture] : look.idle;
            direction = idleDirection = Direction(idleDirection, clip.directions);
            step = gesture >= 0
                ? Mathf.Min((int)gestureTime, clip.Length - 1)
                : (int)(idleTime * clip.framesPerSecond * idleRate) % clip.Length;
        }
        if (body) body.sprite = clip.Body(direction, step);
        if (!shadow) return;
        var drawn = clip.Shadow(direction, step);
        shadow.sprite = drawn != null ? drawn : look.idle.Shadow(direction, 0);
    }

    int Direction(int current, int count)
    {
        float width = 360f / count;
        if (Mathf.Abs(Mathf.DeltaAngle(heading, current * width)) <= width * 0.5f + HysteresisDegrees) return current;
        return Mathf.RoundToInt(Mathf.Repeat(heading, 360f) / width) % count;
    }

    // 0 = down-right on screen, 90 = up-right, 180 = up-left, 270 = down-left (counter-clockwise on the ground).
    static float Heading(Vector2 ground) => Mathf.Atan2(ground.x, -ground.y) * Mathf.Rad2Deg;

    void ApplyVisibility()
    {
        Fade(body);
        Fade(shadow);
    }

    void Fade(SpriteRenderer part)
    {
        if (!part) return;
        var color = part.color;
        color.a = visibility;
        part.color = color;
        part.enabled = visibility > 0f;
    }
}
