using System.Collections;
using System.Collections.Generic;
using NGJ.Combat;
using SlugWhitebox;
using UnityEngine;
using UnityEngine.AI;

namespace Wasteland
{
    public sealed class WastelandRunDirector : SlugLevelFlow
    {
        public int seed = 20261115;
        [Tooltip("启用时每局随机选择遭遇种子。关闭后按配置种子依次重现各局。")]
        public bool varySeed = true;
        public Vector3 playerStart = new Vector3(0, .15f, -31);
        public WastelandArea[] areas;
        public Material spawnMaterial;
        [Min(.2f)] public float spawnWarning = .8f;
        public int ActiveArea { get; private set; } = -1;
        public int CompletedAreas { get; private set; }
        public int Wave { get; private set; }
        public int RunSeed { get; private set; }
        public bool Spawning { get; private set; }
        SlugGame owner;
        int runIndex, variantIndex, openingSide;
        System.Random random;
        readonly List<GameObject> cues = new List<GameObject>();
        public override Vector3 StartPosition => playerStart;
        public override string Title => "循声虫族 / 荒野前哨";
        public override int AreaCount => areas.Length;
        public override string ProgressText => ActiveArea >= 0 ? areas[ActiveArea].displayName + " · 第 " + Wave + "/2 波" :
            CompletedAreas == areas.Length ? "前往撤离点" : "前往下一处入口";

        public override void ResetRun(SlugGame game)
        {
            StopRun();
            owner = game;
            RunSeed = varySeed ? unchecked(seed + runIndex++ * 7919) ^ System.Environment.TickCount : seed;
            random = new System.Random(RunSeed);
            openingSide = random.Next(2) == 0 ? -1 : 1;
            CompletedAreas = Wave = variantIndex = 0;
            ActiveArea = -1; Spawning = false;
            foreach (var area in areas) { area.entrance.SetClosed(false); area.exit.SetClosed(true); }
            game.Message("前往 01 区", 3);
        }

        public override void Tick(SlugGame game)
        {
            if (ActiveArea < 0)
            {
                if(game.progression && game.progression.IntermissionPending)return;
                if (CompletedAreas < areas.Length && areas[CompletedAreas].Contains(game.PlayerPosition, 3)) Activate(CompletedAreas);
                else if (CompletedAreas == areas.Length && Vector3.Distance(game.PlayerPosition, game.exit.position) < 4)
                    game.EndRun("回收完成");
                return;
            }
            if (Spawning || game.Remaining > 0) return;
            if (Wave < 2) StartCoroutine(SpawnWave(true));
            else
            {
                var area = areas[ActiveArea];
                area.entrance.SetClosed(false); area.exit.SetClosed(false);
                CompletedAreas++;
                ActiveArea = -1;
                game.Message("区域肃清", 4);
                game.progression?.AreaCleared(CompletedAreas<areas.Length);
            }
        }

        void Activate(int index)
        {
            ActiveArea = index; Wave = 0;
            owner.sector = index;
            areas[index].entrance.SetClosed(true);
            StartCoroutine(SpawnWave(false));
        }

        IEnumerator SpawnWave(bool reinforcement)
        {
            Spawning = true;
            if (reinforcement)
            {
                owner.Message("增援抵达", 1.5f);
                yield return new WaitForSeconds(1.5f);
            }
            Wave++;
            var area = areas[ActiveArea];
            int count = Wave == 1 ? area.firstWave : area.secondWave;
            var used = new HashSet<Transform>();
            for (int first = 0; first < count;)
            {
                int kind = KindForSpawn(ActiveArea, Wave, first, count);
                bool boss = kind == 2;
                bool opening = ActiveArea == 0 && Wave == 1 && first == 0;
                int end = Mathf.Min(count, first + (opening ? 3 : 4));
                // Keep the boss reveal separate from the previous group.
                if (ActiveArea >= 2 && Wave == 2)
                {
                    if (boss) yield return new WaitUntil(() => owner.Remaining == 0);
                    else end = Mathf.Min(end, count - 1);
                }

                int side = ActiveArea == 0
                    ? (opening ? 0 : openingSide * (Wave == 1 ? 1 : -1))
                    : openingSide * ((ActiveArea + Wave + first / 4) % 2 == 0 ? 1 : -1);
                var group = new List<(int kind, Vector3 position)>();
                for (int index = first; index < end; index++)
                {
                    int actorKind = KindForSpawn(ActiveArea, Wave, index, count);
                    if (!TryReserveSpawn(area, actorKind, side, used, out Vector3 position))
                    {
                        Debug.LogWarning($"跳过无有效出生点的敌人：{area.displayName}，波次 {Wave}，类型 {actorKind}", this);
                        continue;
                    }
                    group.Add((actorKind, position));
                    cues.Add(CreateCue(position, boss));
                }
                if (group.Count > 0)
                {
                    if (boss) owner.Message("震音虫来袭", 2.5f);
                    yield return new WaitForSeconds(boss ? Mathf.Max(1.8f, spawnWarning) : spawnWarning);
                    ClearCues();
                    foreach (var entry in group) SpawnEnemy(area, entry.kind, entry.position);
                }
                first = end;
                if (first < count && opening)
                {
                    yield return new WaitUntil(() => owner.Remaining == 0);
                    owner.Message("命中积攒噪值，可用于武器技能", 3);
                    yield return new WaitForSeconds(.8f);
                }
                else if (first < count) yield return new WaitForSeconds(.45f);
            }
            Spawning = false;
        }

        bool TryReserveSpawn(WastelandArea area, int kind, int side, HashSet<Transform> used, out Vector3 position)
        {
            var candidates = kind == 0 ? area.airSpawns : area.groundSpawns;
            // Fixed anchors keep the layout independent of player movement and frame timing.
            Vector3 anchor = area.entrance.transform.position;
            Transform best = null;
            float bestScore = float.NegativeInfinity;
            position = default;
            foreach (var candidate in candidates)
            {
                if (!candidate || used.Contains(candidate)) continue;
                Vector3 point = candidate.position;
                if (kind != 0)
                {
                    if (!NavMesh.SamplePosition(point, out var hit, 1f, NavMesh.AllAreas)) continue;
                    point = hit.position;
                }
                if (!area.Contains(point, 1f)) continue;
                float distance = Vector2.Distance(new Vector2(point.x, point.z), new Vector2(anchor.x, anchor.z));
                float lateral = point.x - area.bounds.center.x;
                float score = (float)random.NextDouble() * 4f;
                if (side == 0) score -= Mathf.Abs(lateral) * .3f + Mathf.Abs(distance - 14f) * .45f;
                else if (lateral * side > 0) score += 6f;
                // Reserve space around the entrance before ranking flanks.
                if (distance < 9f) score -= 20f + (9f - distance) * 4f;
                if (score <= bestScore) continue;
                best = candidate;
                bestScore = score;
                position = point;
            }
            if (!best) return false;
            used.Add(best);
            return true;
        }

        void SpawnEnemy(WastelandArea area, int kind, Vector3 position)
        {
            var prefab = owner.enemyPrefabs[kind];
            if (kind == 1 && owner.miYinVariants != null && owner.miYinVariants.Length > 0)
                prefab = owner.miYinVariants[variantIndex++ % owner.miYinVariants.Length];
            var actor = Instantiate(prefab, position, Quaternion.identity);
            actor.hasMovementBounds = true;
            actor.movementBounds = area.bounds;
            var adapter = actor.GetComponent<SlugEnemy>() ?? actor.gameObject.AddComponent<SlugEnemy>();
            adapter.Initialize(owner, kind);
            owner.enemies.Add(adapter);
        }

        // 先以眼虫教学，再加入少量精英；Boss 只在终区末波出现一次。
        public static int KindForSpawn(int area, int wave, int index, int count)
        {
            if(area <= 0)return 1;
            bool boss = area >= 2 && wave == 2;
            if(boss && index == count-1)return 2;
            int elites = area == 1 && wave == 1 ? 1 : 2;
            return index >= count-(boss?1:0)-elites ? 0 : 1;
        }

        GameObject CreateCue(Vector3 point, bool boss)
        {
            var go = new GameObject("敌人出现预警");
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = spawnMaterial;
            line.loop = true; line.positionCount = 32;
            line.startWidth = line.endWidth = .065f;
            line.startColor = line.endColor = boss ? new Color(1f, .65f, .15f) : new Color(1f, .2f, .35f);
            float radius = boss ? 1.65f : .9f;
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI * 2 / 32;
                line.SetPosition(i, new Vector3(point.x + Mathf.Cos(a) * radius, .045f, point.z + Mathf.Sin(a) * radius));
            }
            return go;
        }
        void ClearCues()
        {
            foreach (var cue in cues) if (cue) Destroy(cue);
            cues.Clear();
        }

        public override void StopRun()
        {
            StopAllCoroutines();
            ClearCues();
            Spawning = false;
        }
        void OnDisable() { StopRun(); }
    }
}
