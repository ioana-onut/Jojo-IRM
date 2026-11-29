
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.Events;
using TMPro;

public class SafetyGestureDetector : MonoBehaviour
{
    [Header("XR References")]
    public Transform head;
    public Transform trackingOrigin;

    [Header("UI")]
    public TMP_Text statusText;

    [Header("Gesture Settings")]
    public float requiredHoldTime = 1f;
    public float crossingThreshold = 0.035f;
    public float minHandDistance = 0.10f;
    public float maxHandDistance = 0.60f;
    public float maxHeightDifference = 0.30f;

    [Header("Events")]
    public UnityEvent onGestureRecognized = new UnityEvent();

    private XRHandSubsystem handSubsystem;

    private readonly List<XRHandSubsystem> subsystems =
        new List<XRHandSubsystem>();

    private float holdTimer;
    private bool gestureRecognized;

    private void OnEnable()
    {
        holdTimer = 0f;
        gestureRecognized = false;

        SetStatus(
            "Așteptăm gestul de siguranță...",
            new Color32(128, 189, 255, 255)
        );
    }

    private void Update()
    {
        if (gestureRecognized || head == null ||
            trackingOrigin == null)
            return;

        if (handSubsystem == null || !handSubsystem.running)
        {
            FindHandSubsystem();

            if (handSubsystem == null)
            {
                ResetGesture("Tracking indisponibil.");
                return;
            }
        }

        XRHand leftHand = handSubsystem.leftHand;
        XRHand rightHand = handSubsystem.rightHand;

        if (!leftHand.isTracked || !rightHand.isTracked)
        {
            ResetGesture("Ține ambele mâini vizibile.");
            return;
        }

        if (!leftHand.GetJoint(XRHandJointID.Wrist)
                .TryGetPose(out Pose leftPose) ||
            !rightHand.GetJoint(XRHandJointID.Wrist)
                .TryGetPose(out Pose rightPose))
        {
            ResetGesture("Poziția mâinilor nu este disponibilă.");
            return;
        }

        // Transformăm pozițiile încheieturilor
        // din spațiul XR în coordonate globale.
        Vector3 leftWorld =
            trackingOrigin.TransformPoint(leftPose.position);

        Vector3 rightWorld =
            trackingOrigin.TransformPoint(rightPose.position);

        // Calculăm pozițiile relativ la utilizator.
        Vector3 leftLocal =
            head.InverseTransformPoint(leftWorld);

        Vector3 rightLocal =
            head.InverseTransformPoint(rightWorld);

        if (IsSafetyGesture(leftLocal, rightLocal))
        {
            holdTimer += Time.unscaledDeltaTime;

            SetStatus(
                "Menține gestul...",
                new Color32(233, 203, 134, 255)
            );

            if (holdTimer >= requiredHoldTime)
            {
                gestureRecognized = true;

                SetStatus(
                    "Gest recunoscut cu succes!",
                    new Color32(128, 217, 174, 255)
                );

                Debug.Log("[Jojo] Gestul de siguranță a fost detectat.");

                onGestureRecognized.Invoke();
            }
        }
        else
        {
            ResetGesture("Așteptăm gestul de siguranță...");
        }
    }

    private bool IsSafetyGesture(Vector3 left, Vector3 right)
    {
        bool handsCrossed =
            left.x > crossingThreshold &&
            right.x < -crossingThreshold;

        float distance = Vector3.Distance(left, right);

        bool handsClose =
            distance >= minHandDistance &&
            distance <= maxHandDistance;

        bool similarHeight =
            Mathf.Abs(left.y - right.y) <= maxHeightDifference;

        bool handsInFront =
            left.z > 0.05f && left.z < 0.85f &&
            right.z > 0.05f && right.z < 0.85f;

        return handsCrossed &&
               handsClose &&
               similarHeight &&
               handsInFront;
    }

    private void FindHandSubsystem()
    {
        handSubsystem = null;

        subsystems.Clear();
        SubsystemManager.GetSubsystems(subsystems);

        foreach (XRHandSubsystem subsystem in subsystems)
        {
            if (subsystem.running)
            {
                handSubsystem = subsystem;
                break;
            }
        }
    }

    private void ResetGesture(string message)
    {
        holdTimer = 0f;

        SetStatus(
            message,
            new Color32(128, 189, 255, 255)
        );
    }

    private void SetStatus(string message, Color color)
    {
        if (statusText == null)
            return;

        statusText.text = message;
        statusText.color = color;
    }
}
