using UnityEngine;

// Enabled by verify.py --project after the client sources are present.
public static class FlightContract
{
    public static MonoBehaviour Attach(GameObject root) => root.AddComponent<Solar.Flight>();
}
