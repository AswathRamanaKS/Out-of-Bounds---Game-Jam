using System;
using System.Collections.Generic;
using UnityEngine;

/// Keeps up to `maxActive` flies alive inside a FlightVolume, reusing a fixed pool (no runtime
/// Instantiate/Destroy once warmed up). Harvested or despawned flies return to the pool.
public class FlySpawner : MonoBehaviour
{
    public FlyAgent flyPrefab;
    public FlightVolume volume;
    [Tooltip("Flies created up front. The spawner never makes more than this.")]
    public int poolSize = 10;
    public int maxActive = 6;
    [Tooltip("Seconds between spawns while below maxActive.")]
    public float spawnInterval = 1.2f;
    public bool spawnOnStart = true;

    public event Action<FlyAgent> Spawned;

    readonly List<FlyAgent> pool = new List<FlyAgent>();
    float timer;

    public int ActiveCount { get { int n = 0; foreach (var f in pool) if (f && f.gameObject.activeSelf) n++; return n; } }
    public IReadOnlyList<FlyAgent> Pool => pool;

    void Awake()
    {
        if (!flyPrefab) { Debug.LogWarning($"{name}: FlySpawner has no fly prefab.", this); return; }
        for (int i = 0; i < poolSize; i++)
        {
            FlyAgent fly = Instantiate(flyPrefab, transform);
            fly.name = $"{flyPrefab.name} {i + 1}";
            fly.volume = volume;
            fly.gameObject.SetActive(false);
            pool.Add(fly);
        }
    }

    void Start()
    {
        if (spawnOnStart)
            for (int i = 0; i < maxActive; i++) Spawn();
    }

    void Update()
    {
        if (ActiveCount >= maxActive) { timer = 0f; return; }
        timer += Time.deltaTime;
        if (timer >= spawnInterval) { timer = 0f; Spawn(); }
    }

    /// Brings one pooled fly to life at a random spot in the volume. Null if the pool is used up.
    public FlyAgent Spawn()
    {
        if (ActiveCount >= maxActive) return null;
        foreach (var fly in pool)
        {
            if (!fly || fly.gameObject.activeSelf) continue;
            // A few tries: a spot with no free space nearby is refused by the fly.
            for (int attempt = 0; attempt < 5; attempt++)
            {
                if (!fly.Spawn(volume ? volume.RandomPoint(fly.volumeMargin) : transform.position, volume)) continue;
                Spawned?.Invoke(fly);
                return fly;
            }
            return null;
        }
        return null;
    }

    /// Sends every fly back to the pool (e.g. on a level reset; safe to call repeatedly). Webs drop them too.
    public void ResetAll()
    {
        foreach (var fly in pool) if (fly) fly.Despawn();
        timer = 0f;
    }
}
