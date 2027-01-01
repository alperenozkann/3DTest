#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;

/// <summary>Editor only: lets the automated play test look at each frame after bones, skinning and cloth are final.</summary>
public class ScoutTestHook : MonoBehaviour
{
    public static Action Late;

    private IEnumerator Start()
    {
        WaitForEndOfFrame end = new WaitForEndOfFrame();
        while (enabled) { yield return end; if (Late != null) Late(); }
    }
}
#endif
