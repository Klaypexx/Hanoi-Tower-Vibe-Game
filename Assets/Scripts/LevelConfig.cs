using System;
using UnityEngine;

/// <summary>
/// Single level definition.
/// </summary>
[Serializable]
public class LevelConfig
{
    [Min(3)]
    public int pieceCount = 3;

    [Tooltip("Seconds allowed for the level. 0 means no limit.")]
    [Min(0)]
    public float timeLimitSeconds = 30f;

    [Tooltip("Max allowed moves. 0 means unlimited.")]
    [Min(0)]
    public int moveLimit = 0;
}

/// <summary>
/// Container for level set that can be assigned in the inspector.
/// </summary>
[CreateAssetMenu(fileName = "LevelLibrary", menuName = "Ranzhir/LevelLibrary", order = 0)]
public class LevelLibrary : ScriptableObject
{
    public LevelConfig[] levels;
}

