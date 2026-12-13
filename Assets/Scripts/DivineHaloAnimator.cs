using UnityEngine;

public class DivineHaloAnimator : MonoBehaviour
{
    [SerializeField] private Transform ringInner;
    [SerializeField] private Transform ringMiddle;
    [SerializeField] private Transform ringOuter;

    [SerializeField] private float innerSpeed = 40f;
    [SerializeField] private float middleSpeed = -28f;
    [SerializeField] private float outerSpeed = 20f;

    [SerializeField] private float hoverAmplitude = 0.03f;
    [SerializeField] private float hoverFrequency = 1.5f;

    private Vector3 initialLocalPosition;

    public void SetRings(Transform inner, Transform middle, Transform outer)
    {
        ringInner = inner;
        ringMiddle = middle;
        ringOuter = outer;
    }

    private void Awake()
    {
        if (ringInner == null) ringInner = transform.Find("Ring_Inner");
        if (ringMiddle == null) ringMiddle = transform.Find("Ring_Middle");
        if (ringOuter == null) ringOuter = transform.Find("Ring_Outer");
    }

    private void Start()
    {
        initialLocalPosition = transform.localPosition;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (ringInner != null) ringInner.Rotate(Vector3.up, innerSpeed * dt, Space.Self);
        if (ringMiddle != null) ringMiddle.Rotate(Vector3.up, middleSpeed * dt, Space.Self);
        if (ringOuter != null) ringOuter.Rotate(Vector3.up, outerSpeed * dt, Space.Self);

        float hoverOffset = Mathf.Sin(Time.time * hoverFrequency) * hoverAmplitude;
        transform.localPosition = initialLocalPosition + new Vector3(0f, hoverOffset, 0f);
    }
}
