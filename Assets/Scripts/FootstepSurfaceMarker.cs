using UnityEngine;

public enum FootstepSurface
{
    Grass,
    Dirt,
    Stone,
    Wood
}

public class FootstepSurfaceMarker : MonoBehaviour
{
    [Header("Yüzey Türü")]
    public FootstepSurface surfaceType = FootstepSurface.Stone;
}
