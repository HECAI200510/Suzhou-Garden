using UnityEngine;

// The recovered animator contains five page-turn clips for six spreads.
// Scrub the same clips backwards when the reader asks for the previous page.
public class book : MonoBehaviour
{
    public Animator animator;
    private static readonly string[] States = { "New Animation","New State","book2","book3","book4","book5" };
    private static readonly int[] Hashes = System.Array.ConvertAll(States,s=>Animator.StringToHash("Base Layer."+s));
    private int openedFrame, from, target, clip;
    private float elapsed, length;
    private bool turning;
    public int Page { get; private set; }
    public int Count => States.Length;
    public bool IsTurning => turning;

    private void Awake() => animator = GetComponent<Animator>();

    private void OnEnable()
    {
        openedFrame = Time.frameCount;
        Page = target = 0;
        turning = false;
        if (!animator) return;
        animator.speed = 0;
        animator.ResetTrigger("Open");
        animator.Play(Hashes[0],0,0);
        animator.Update(0);
    }

    public void PlayAnimation() => Turn(1);
    public void Previous() => Turn(-1);

    private void Turn(int direction)
    {
        if (!animator || turning || !isActiveAndEnabled || Time.frameCount == openedFrame) return;
        from = Page;
        target = (Page + direction + Count) % Count;
        if (Mathf.Abs(target - from) != 1)
        {
            // There is no animated spread from the final page to the first.
            Page = target;
            Pose(Mathf.Max(1,Page),Page == 0 ? 0 : 1);
            return;
        }
        elapsed = 0;
        turning = true;
        clip = Mathf.Max(from,target);
        Pose(clip,from>target ? 1 : 0);
        length = Mathf.Clamp(animator.GetCurrentAnimatorStateInfo(0).length,.4f,1.2f);
        if (float.IsNaN(length)) length = .96f;
    }

    private void Pose(int state,float t)
    {
        animator.Play(Hashes[state],0,Mathf.Clamp01(t));
        animator.Update(0);
    }

    private void Update()
    {
        if (!animator || Time.frameCount == openedFrame || GardenApiSettingsPanel.BlockGameplayInput) return;
        if (turning)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / length);
            Pose(clip,from>target ? 1-t : t);
            if (t < 1) return;
            turning = false;
            Page = target;
            // Some imported clips begin with an intermediate frame of the preceding turn.
            if (from>target) Pose(Mathf.Max(1,Page),Page == 0 ? 0 : 1);
        }
        if (Input.GetKeyDown(KeyCode.LeftArrow)) Previous();
        else if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.RightArrow)) PlayAnimation();
    }
}
