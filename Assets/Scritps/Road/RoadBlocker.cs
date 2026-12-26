using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Registry for active road hazards. ScoreManager uses it for near-miss tracking.
/// </summary>
public class RoadBlocker : MonoBehaviour
{
    private static readonly List<RoadBlocker> ActiveBlockers = new List<RoadBlocker>();
    public static IReadOnlyList<RoadBlocker> Active => ActiveBlockers;

    private Collider2D _blockerCollider;

    public Collider2D BlockerCollider
    {
        get
        {
            if (_blockerCollider == null) _blockerCollider = GetComponentInChildren<Collider2D>();
            return _blockerCollider;
        }
    }

    private void Awake()
    {
        _blockerCollider = GetComponentInChildren<Collider2D>();
    }

    private void OnEnable()
    {
        if (!ActiveBlockers.Contains(this)) ActiveBlockers.Add(this);
    }

    private void OnDisable()
    {
        ActiveBlockers.Remove(this);
    }
}
