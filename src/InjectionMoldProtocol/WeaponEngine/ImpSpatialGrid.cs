using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppVampireSurvivors.Objects.Characters;
using UnityEngine;

using Object = UnityEngine.Object;
using Math = System.Math;
using Random = UnityEngine.Random;

namespace InjectionMoldProtocol.WeaponEngine;

/// <summary>
/// 50 ms refreshed 2D spatial hash grid over active EnemyControllers.
/// Queries populate caller-owned reusable List buffers with zero per-query heap allocation.
/// </summary>
internal static class ImpSpatialGrid
{
	private const float InvCellSize = 0.5f; // 2.0 world units per cell
	private const float RefreshIntervalSec = 0.05f;

	private struct EnemyEntry
	{
		public EnemyController Enemy;
		public Vector2 Pos;
		public float Hp;
		public bool IsBoss;
	}

	private static readonly List<EnemyEntry> _allEnemies = new List<EnemyEntry>(512);
	private static readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>(256);
	private static readonly Stack<List<int>> _bucketPool = new Stack<List<int>>(256);
	private static readonly List<long> _activeKeys = new List<long>(256);
	private static float _lastRefreshUnscaled = -10f;

	public static int ActiveEnemyCount => _allEnemies.Count;

	private static long PackCell(int cx, int cy) => ((long)cx << 32) ^ (uint)cy;
	private static int ToCell(float coord) => (int)Math.Floor(coord * InvCellSize);

	public static void Reset()
	{
		_allEnemies.Clear();
		RecycleBuckets();
		_lastRefreshUnscaled = -10f;
	}

	private static void RecycleBuckets()
	{
		for (int i = 0; i < _activeKeys.Count; i++)
		{
			if (_cells.TryGetValue(_activeKeys[i], out List<int> list))
			{
				list.Clear();
				_bucketPool.Push(list);
			}
		}
		_cells.Clear();
		_activeKeys.Clear();
	}

	public static void Refresh(float dt, bool force = false)
	{
		float now = Time.unscaledTime;
		if (!force && now - _lastRefreshUnscaled < RefreshIntervalSec) return;
		_lastRefreshUnscaled = now;

		_allEnemies.Clear();
		RecycleBuckets();

		try
		{
			Il2CppArrayBase<EnemyController> found = Object.FindObjectsOfType<EnemyController>();
			if (found == null) return;

			for (int i = 0; i < found.Length; i++)
			{
				EnemyController ec = found[i];
				if ((Object)(object)ec == (Object)null) continue;
				try
				{
					if (ec.IsUnitDead()) continue;
					Transform tr = ((Component)ec).transform;
					if ((Object)(object)tr == (Object)null) continue;
					Vector3 p = tr.position;
					float hp = 1f;
					bool boss = false;
					try { hp = ec.CurrentHealth(); } catch { }
					try { boss = ec.IsBoss; } catch { }

					int idx = _allEnemies.Count;
					_allEnemies.Add(new EnemyEntry { Enemy = ec, Pos = new Vector2(p.x, p.y), Hp = hp, IsBoss = boss });

					long key = PackCell(ToCell(p.x), ToCell(p.y));
					if (!_cells.TryGetValue(key, out List<int> bucket))
					{
						bucket = _bucketPool.Count > 0 ? _bucketPool.Pop() : new List<int>(8);
						_cells[key] = bucket;
						_activeKeys.Add(key);
					}
					bucket.Add(idx);
				}
				catch { }
			}
		}
		catch { }
	}

	private static bool IsAlive(EnemyController ec)
	{
		if ((Object)(object)ec == (Object)null) return false;
		try { return !ec.IsUnitDead(); } catch { return false; }
	}

	public static void QueryCircle(Vector2 center, float radius, List<EnemyController> results)
	{
		results.Clear();
		if (_allEnemies.Count == 0 || radius <= 0f) return;

		float r2 = radius * radius;
		int minX = ToCell(center.x - radius), maxX = ToCell(center.x + radius);
		int minY = ToCell(center.y - radius), maxY = ToCell(center.y + radius);

		for (int cx = minX; cx <= maxX; cx++)
		{
			for (int cy = minY; cy <= maxY; cy++)
			{
				if (!_cells.TryGetValue(PackCell(cx, cy), out List<int> bucket)) continue;
				for (int i = 0; i < bucket.Count; i++)
				{
					EnemyEntry e = _allEnemies[bucket[i]];
					float dx = e.Pos.x - center.x, dy = e.Pos.y - center.y;
					if (dx * dx + dy * dy <= r2 && IsAlive(e.Enemy)) results.Add(e.Enemy);
				}
			}
		}
	}

	public static void QueryCone(Vector2 origin, Vector2 dir, float range, float halfAngleDeg, List<EnemyController> results)
	{
		results.Clear();
		if (_allEnemies.Count == 0 || range <= 0f) return;

		float len = dir.magnitude;
		Vector2 ndir = len > 0.0001f ? (dir / len) : Vector2.right;
		float cosHalf = (float)Math.Cos(halfAngleDeg * Math.PI / 180.0);
		float r2 = range * range;

		int minX = ToCell(origin.x - range), maxX = ToCell(origin.x + range);
		int minY = ToCell(origin.y - range), maxY = ToCell(origin.y + range);

		for (int cx = minX; cx <= maxX; cx++)
		{
			for (int cy = minY; cy <= maxY; cy++)
			{
				if (!_cells.TryGetValue(PackCell(cx, cy), out List<int> bucket)) continue;
				for (int i = 0; i < bucket.Count; i++)
				{
					EnemyEntry e = _allEnemies[bucket[i]];
					float dx = e.Pos.x - origin.x, dy = e.Pos.y - origin.y;
					float d2 = dx * dx + dy * dy;
					if (d2 > r2) continue;
					if (d2 > 0.0004f)
					{
						float dot = (dx * ndir.x + dy * ndir.y) / (float)Math.Sqrt(d2);
						if (dot < cosHalf) continue;
					}
					if (IsAlive(e.Enemy)) results.Add(e.Enemy);
				}
			}
		}
	}

	public static void QueryCapsule(Vector2 a, Vector2 b, float radius, List<EnemyController> results)
	{
		results.Clear();
		if (_allEnemies.Count == 0 || radius <= 0f) return;

		int minX = ToCell(Math.Min(a.x, b.x) - radius), maxX = ToCell(Math.Max(a.x, b.x) + radius);
		int minY = ToCell(Math.Min(a.y, b.y) - radius), maxY = ToCell(Math.Max(a.y, b.y) + radius);

		Vector2 ab = b - a;
		float abLen2 = ab.x * ab.x + ab.y * ab.y;
		float r2 = radius * radius;

		for (int cx = minX; cx <= maxX; cx++)
		{
			for (int cy = minY; cy <= maxY; cy++)
			{
				if (!_cells.TryGetValue(PackCell(cx, cy), out List<int> bucket)) continue;
				for (int i = 0; i < bucket.Count; i++)
				{
					EnemyEntry e = _allEnemies[bucket[i]];
					float t = abLen2 > 0.00001f ? Math.Clamp(((e.Pos.x - a.x) * ab.x + (e.Pos.y - a.y) * ab.y) / abLen2, 0f, 1f) : 0f;
					float dx = e.Pos.x - (a.x + ab.x * t);
					float dy = e.Pos.y - (a.y + ab.y * t);
					if (dx * dx + dy * dy <= r2 && IsAlive(e.Enemy)) results.Add(e.Enemy);
				}
			}
		}
	}

	public static EnemyController FindClosest(Vector2 origin, float maxRange, EnemyController exclude = null)
	{
		if (_allEnemies.Count == 0 || maxRange <= 0f) return null;
		float bestD2 = maxRange * maxRange;
		EnemyController best = null;

		int minX = ToCell(origin.x - maxRange), maxX = ToCell(origin.x + maxRange);
		int minY = ToCell(origin.y - maxRange), maxY = ToCell(origin.y + maxRange);

		for (int cx = minX; cx <= maxX; cx++)
		{
			for (int cy = minY; cy <= maxY; cy++)
			{
				if (!_cells.TryGetValue(PackCell(cx, cy), out List<int> bucket)) continue;
				for (int i = 0; i < bucket.Count; i++)
				{
					EnemyEntry e = _allEnemies[bucket[i]];
					if ((Object)(object)exclude != (Object)null && (Object)(object)e.Enemy == (Object)(object)exclude) continue;
					float dx = e.Pos.x - origin.x, dy = e.Pos.y - origin.y;
					float d2 = dx * dx + dy * dy;
					if (d2 < bestD2 && IsAlive(e.Enemy)) { bestD2 = d2; best = e.Enemy; }
				}
			}
		}
		return best;
	}

	public static EnemyController FindStrongest(Vector2 origin, float maxRange)
	{
		if (_allEnemies.Count == 0 || maxRange <= 0f) return null;
		float r2 = maxRange * maxRange;
		float bestScore = -1f;
		EnemyController best = null;

		for (int i = 0; i < _allEnemies.Count; i++)
		{
			EnemyEntry e = _allEnemies[i];
			float dx = e.Pos.x - origin.x, dy = e.Pos.y - origin.y;
			if (dx * dx + dy * dy > r2) continue;
			float score = e.Hp + (e.IsBoss ? 100000f : 0f);
			if (score > bestScore && IsAlive(e.Enemy)) { bestScore = score; best = e.Enemy; }
		}
		return best;
	}

	public static EnemyController FindRandomInCircle(Vector2 origin, float radius)
	{
		if (_allEnemies.Count == 0 || radius <= 0f) return null;
		float r2 = radius * radius;
		EnemyController chosen = null;
		int count = 0;

		int minX = ToCell(origin.x - radius), maxX = ToCell(origin.x + radius);
		int minY = ToCell(origin.y - radius), maxY = ToCell(origin.y + radius);

		for (int cx = minX; cx <= maxX; cx++)
		{
			for (int cy = minY; cy <= maxY; cy++)
			{
				if (!_cells.TryGetValue(PackCell(cx, cy), out List<int> bucket)) continue;
				for (int i = 0; i < bucket.Count; i++)
				{
					EnemyEntry e = _allEnemies[bucket[i]];
					float dx = e.Pos.x - origin.x, dy = e.Pos.y - origin.y;
					if (dx * dx + dy * dy <= r2 && IsAlive(e.Enemy))
					{
						count++;
						if (Random.Range(0, count) == 0) chosen = e.Enemy;
					}
				}
			}
		}
		return chosen;
	}

	public static bool FindDensestCluster(Vector2 origin, float searchRadius, out Vector2 clusterCenter)
	{
		clusterCenter = origin;
		if (_allEnemies.Count == 0) return false;
		float r2 = searchRadius * searchRadius;
		int minX = ToCell(origin.x - searchRadius), maxX = ToCell(origin.x + searchRadius);
		int minY = ToCell(origin.y - searchRadius), maxY = ToCell(origin.y + searchRadius);

		int bestCount = 0;
		Vector2 bestSum = Vector2.zero;
		for (int cx = minX; cx <= maxX; cx++)
		{
			for (int cy = minY; cy <= maxY; cy++)
			{
				if (!_cells.TryGetValue(PackCell(cx, cy), out List<int> bucket) || bucket.Count == 0) continue;
				int cnt = 0;
				Vector2 sum = Vector2.zero;
				for (int i = 0; i < bucket.Count; i++)
				{
					EnemyEntry e = _allEnemies[bucket[i]];
					float dx = e.Pos.x - origin.x, dy = e.Pos.y - origin.y;
					if (dx * dx + dy * dy <= r2 && IsAlive(e.Enemy)) { cnt++; sum += e.Pos; }
				}
				if (cnt > bestCount) { bestCount = cnt; bestSum = sum; }
			}
		}

		if (bestCount > 0) { clusterCenter = bestSum / bestCount; return true; }
		return false;
	}

	public static float SumEnemyHpInRadius(Vector2 origin, float radius)
	{
		if (_allEnemies.Count == 0 || radius <= 0f) return 0f;
		float r2 = radius * radius;
		float total = 0f;
		int minX = ToCell(origin.x - radius), maxX = ToCell(origin.x + radius);
		int minY = ToCell(origin.y - radius), maxY = ToCell(origin.y + radius);

		for (int cx = minX; cx <= maxX; cx++)
		{
			for (int cy = minY; cy <= maxY; cy++)
			{
				if (!_cells.TryGetValue(PackCell(cx, cy), out List<int> bucket)) continue;
				for (int i = 0; i < bucket.Count; i++)
				{
					EnemyEntry e = _allEnemies[bucket[i]];
					float dx = e.Pos.x - origin.x, dy = e.Pos.y - origin.y;
					if (dx * dx + dy * dy <= r2 && IsAlive(e.Enemy)) total += Math.Max(0f, e.Hp);
				}
			}
		}
		return total;
	}
}
