using System.Collections.Generic;
using static InteractionPiece;
using static CubeBoard;
using Wave = System.Collections.Generic.Dictionary<int, (InteractionPiece Piece, CubeEdge Direction, System.Collections.Generic.List<int> Sources)>;

/// <summary>예제의 점유 종류와 반응 실패를 구분합니다. 종류별 연속 순서는 범위 판정과 카탈로그 번호 변환에 사용됩니다.</summary>
internal enum InteractionPiece
{
    Empty, Fire, Water, Dirt, Grass, Wind, Ice, Tree, Rock, Hole, Puddle, Pit, Spikes, Fixed, Blocked, Npc
}

/// <summary>이동과 모든 연쇄 결과를 복사본에 계산해 실패 시 원본을 유지한다.</summary>
internal sealed class InteractionBoard
{
    #region Constants and Fields

    // 칸별 반응 대상을 저장하며 이동 계획마다 복사합니다.
    internal readonly InteractionPiece[] Cells = new InteractionPiece[StageData.CellCount];
    // 바람 등의 영향으로 밀 수 있게 된 장애물을 표시합니다.
    internal readonly bool[] Mobile = new bool[StageData.CellCount];
    // 점유물과 별개로 유지하며 연쇄 확산에서 제외할 목표 칸입니다.
    internal readonly bool[] Goals = new bool[StageData.CellCount];
    // 현재 상태에서 플레이어가 차지하는 칸 번호입니다.
    internal int Player;
    // 이전 행동의 연출 목록은 이력에 넣을 때 내부 배열까지 놓아줍니다.
    private List<int> _pushed;
    private List<InteractionEvent> _events;
    /// <summary>밀기 연출에 사용할 출발 칸을 플레이어와 가까운 순서로 기록합니다.</summary>
    internal List<int> Pushed => _pushed ??= new();
    /// <summary>이번 행동에서 확정된 반응을 재생 순서대로 보관합니다.</summary>
    internal List<InteractionEvent> Events => _events ??= new();
    // 장애물 생성으로 플레이어가 밀려날 때의 출발·도착 칸과 도착 방향입니다.
    internal CubeMovePlan Knockback;
    // 넉백 출발 면 기준 밀려나는 로컬 방향입니다.
    internal CubeEdge KnockbackDirection;
    /// <summary>이번 행동에서 장애물 생성에 의한 플레이어 넉백이 발생하면 true입니다.</summary>
    internal bool HasKnockback => Knockback.Start != Knockback.Target;

    #endregion

    #region Public Methods

    /// <summary>완료된 행동의 연출만 제거하고 복원할 칸 상태와 플레이어 위치는 그대로 둡니다.</summary>
    internal void ReleaseStepEffects()
    {
        _pushed = null;
        _events = null;
        Knockback = default;
        KnockbackDirection = default;
    }

    /// <summary>원본을 유지한 채 복사본에서 한 걸음과 연쇄 반응을 계산합니다.</summary>
    /// <param name="direction">출발 면 기준 진행 방향입니다.</param>
    /// <param name="move">성공한 경우에만 사용할 이동 경로입니다. 밀린 칸은 반환 보드의 Pushed에 있습니다.</param>
    /// <returns>성공하면 다음 보드, 이동이나 반응이 막히면 null입니다.</returns>
    internal InteractionBoard Plan(CubeEdge direction, out CubeMovePlan move)
    {
        int target = Advance(Player, direction, out var arrival);
        move = new CubeMovePlan(Player, target, arrival);
        // 빈칸과 함정은 바로 진입하고, 밀 수 없는 장애물은 보드 복사 전에 거릅니다.
        var piece = Cells[target];
        bool canEnter = piece == Empty || IsTrap(piece);
        if (!canEnter && !IsItem(piece) && !Mobile[target]) return null;

        var next = new InteractionBoard { Player = target };
        Cells.CopyTo(next.Cells, 0);
        Mobile.CopyTo(next.Mobile, 0);
        Goals.CopyTo(next.Goals, 0);
        if (canEnter) return next;

        var index = target;
        var heading = arrival;
        do
        {
            next.Pushed.Add(index);
            index = Advance(index, heading, out heading);
            if (index == Player) return null;
        } while (IsItem(Cells[target]) && IsItem(Cells[index]));

        var last = next.Pushed[^1];
        for (var i = next.Pushed.Count - 1; i > 0; i--)
            next.Cells[next.Pushed[i]] = Cells[next.Pushed[i - 1]];
        next.Cells[target] = Empty;
        next.Mobile[target] = false;
        if (Cells[index] == Empty)
        {
            next.Cells[index] = Cells[last];
            next.Mobile[index] = Mobile[last];
        }
        else if (!next.React(Cells[last], index, heading)) return null;
        return next;
    }

    /// <summary>연속으로 밀 수 있는 아이템 범위를 검사합니다.</summary>
    /// <param name="p">검사할 점유 종류입니다.</param>
    /// <returns>Fire부터 Wind까지이면 true입니다.</returns>
    internal static bool IsItem(InteractionPiece p) => p >= Fire && p <= Wind;
    /// <summary>플레이어가 진입할 수 있는 함정 범위를 검사합니다.</summary>
    /// <param name="p">검사할 점유 종류입니다.</param>
    /// <returns>Hole부터 Spikes까지이면 true입니다.</returns>
    internal static bool IsTrap(InteractionPiece p) => p >= Hole && p <= Spikes;
    /// <summary>상호작용과 연쇄 반응 대상인 장애물 범위를 검사합니다.</summary>
    /// <param name="p">검사할 점유 종류입니다.</param>
    /// <returns>Ice부터 Rock까지이면 true입니다.</returns>
    internal static bool IsObstacle(InteractionPiece p) => p >= Ice && p <= Rock;

    #endregion

    #region Private Methods

    /// <summary>이동한 물체와 도착 칸의 조합으로 기본 반응을 결정합니다.</summary>
    /// <param name="item">반응을 일으키는 물체입니다.</param>
    /// <param name="target">도착 칸의 기존 점유물입니다.</param>
    /// <returns>반응 결과이며 허용되지 않는 조합은 Blocked입니다.</returns>
    private static InteractionPiece Result(InteractionPiece item, InteractionPiece target) => (item, target) switch
    {
        (Water, Ice or Tree) => target,
        (Fire, Ice) or (Water, Hole) => Puddle,
        (Fire, Tree or Hole) => Pit,
        (Dirt, Tree) or (Tree, Puddle or Spikes) => Grass,
        (Grass, Rock) or (Dirt, Hole) or (Ice, Pit) or (Rock, Puddle or Pit)
            => Empty,
        (Wind, Ice or Tree or Rock) => target,
        (Water, Pit) => Dirt,
        (Fire, Puddle) or (Ice, Spikes) => Water,
        (Dirt, Spikes) => Rock,
        (Grass, Puddle) => Tree,
        (Grass, Pit) => Fire,
        (Ice, Puddle) or (Tree, Pit) or (Rock, Spikes) => target,
        (Ice or Tree or Rock, Hole) => item,
        _ => Blocked
    };

    /// <summary>밀린 물체의 반응을 적용하고 필요하면 연결된 구멍이나 주변 칸을 갱신합니다.</summary>
    /// <param name="piece">밀려온 물체입니다.</param>
    /// <param name="index">충돌한 칸 번호입니다.</param>
    /// <param name="heading">도착 면 기준 진행 방향입니다.</param>
    /// <returns>반응이 성립하면 true입니다. 실패하면 계산 중인 보드를 버립니다.</returns>
    private bool React(InteractionPiece piece, int index, CubeEdge heading)
    {
        var target = Cells[index];
        bool reverseItem = IsObstacle(piece) && IsItem(target);
        // 이미 이동 가능한 장애물은 바람 원소와 상호작용할 수 없습니다.
        if (reverseItem && target == Wind) return false;
        var result = reverseItem ? Result(target, piece) : Result(piece, target);
        if (result == Blocked) return false;
        int source = Pushed[^1];
        // 소모와 대상 변화는 같은 충돌 정보를 공유합니다. 실패한 계획은 통째로 폐기됩니다.
        if (IsItem(piece) || reverseItem)
            Events.Add(new(0, InteractionEventKind.ConsumeItem, source, index, target, piece, result, heading));
        if (piece == Wind)
        {
            if (Mobile[index]) return false;

            Mobile[index] = true;
            Events.Add(new(0, InteractionEventKind.SetMobile, source, index, target, piece, result, heading));
            return true;
        }
        if (target == Hole)
        {
            int other = CubeTopology.GetOppositeIndex(index);
            if (Cells[other] != Hole) return false;
            Cells[other] = IsItem(piece) ? Empty : piece;
            Mobile[other] = !IsItem(piece);
            if (IsObstacle(piece))
            {
                Cells[index] = Empty;
                Mobile[index] = false;
                RecordFall(0, source, index, other, piece, heading);
                return true;
            }
            Events.Add(new(0, ChangeKind(target, result), source, index, target, piece, result, heading));
            Events.Add(new(0, InteractionEventKind.Remove, index, other, Hole, piece, Empty, heading));
        }
        else if (result == (reverseItem ? piece : target))
        {
            var spreadPiece = reverseItem ? piece : target;
            if (reverseItem)
            {
                // 물 원소 칸으로 진입한 중심 장애물만 기존 이동 가능 상태를 유지합니다.
                Cells[index] = piece;
                Mobile[index] = true;
            }
            Events.Add(new(0, InteractionEventKind.Spread, source, index, target, piece, result, heading));
            return ResolveWaves(index, spreadPiece, heading);
        }
        else Events.Add(new(0, ChangeKind(target, result), source, index, target, piece, result, heading));
        Cells[index] = result;
        Mobile[index] = false;
        return true;
    }

    /// <summary>빈칸 여부에 따라 일반적인 점유 변화의 종류를 결정합니다.</summary>
    private static InteractionEventKind ChangeKind(InteractionPiece before, InteractionPiece after) =>
        after == Empty ? InteractionEventKind.Remove :
        before == Empty ? InteractionEventKind.Spawn : InteractionEventKind.Transform;

    /// <summary>연결된 구멍의 입구와 출구를 같은 단계에 기록합니다.</summary>
    private void RecordFall(int wave, int source, int entry, int exit, InteractionPiece piece, CubeEdge direction)
    {
        Events.Add(new(wave, InteractionEventKind.HoleFall, source, entry, Hole, piece, Empty, direction));
        Events.Add(new(wave, InteractionEventKind.HoleArrive, entry, exit, Hole, piece, piece, direction));
    }

    /// <summary>다음 단계의 확산 후보를 모으고 서로 다른 종류가 겹친 칸을 차단합니다.</summary>
    /// <param name="wave">다음 단계에서 처리할 도착 칸별 후보입니다.</param>
    /// <param name="center">확산 중심 칸입니다.</param>
    /// <param name="piece">퍼질 물체의 종류입니다.</param>
    /// <param name="direction">확산 축을 정할 진행 방향입니다.</param>
    /// <param name="source">성공 시 확정할 원천 노드이며 최초 확산에서는 -1입니다.</param>
    private static void Spread(Wave wave, int center, InteractionPiece piece, CubeEdge direction, int source)
    {
        for (var n = 0; n < 4; n++)
        {
            if (piece == Ice && n % 2 == 0 || piece == Tree && n % 2 == 1) continue;
            var tile = Advance(center, (CubeEdge)(((int)direction + n) & 3), out var arrival);
            if (wave.TryGetValue(tile, out var existing))
            {
                if (existing.Piece == piece) existing.Sources.Add(source);
                else wave[tile] = (Blocked, arrival, existing.Sources);
                continue;
            }
            wave.Add(tile, (piece, arrival, new List<int> { source }));
        }
    }

    /// <summary>생성·확산 물체와 대상 칸의 기존 점유물 간 연쇄 반응 결과를 판정합니다.</summary>
    /// <param name="piece">이번 웨이브로 유입되는 생성·확산 물체입니다.</param>
    /// <param name="old">대상 칸의 기존 점유물입니다.</param>
    /// <param name="result">반응이 성립했을 때 해당 칸에 남을 점유물입니다.</param>
    /// <param name="spreads">이 반응이 추가 생성 또는 4방향 확산을 유발하면 true입니다.</param>
    /// <param name="becomesMobile">바람 원소와의 반응으로 이동 가능 상태가 되면 true입니다.</param>
    /// <returns>유효한 배치 또는 연쇄 반응이면 true입니다.</returns>
    private static bool TryResolveWaveHit(InteractionPiece piece, InteractionPiece old,
        out InteractionPiece result, out bool spreads, out bool becomesMobile)
    {
        spreads = false;
        becomesMobile = false;
        if (old == Empty)
        {
            result = piece;
            return true;
        }
        if (IsItem(old))
        {
            result = Result(old, piece);
            if (result == Blocked) return false;
            spreads = old == Water && result == piece;
            becomesMobile = old == Wind;
            return true;
        }
        if (IsObstacle(old) && IsTrap(piece))
        {
            result = Result(old, piece);
            if (result == Blocked) return false;
            spreads = result == piece;
            return true;
        }
        if (IsTrap(old) && IsObstacle(piece))
        {
            result = Result(piece, old);
            if (result == Blocked) return false;
            spreads = result == old;
            return true;
        }
        result = Blocked;
        return false;
    }

    /// <summary>확산과 연쇄 반응을 단계별로 적용하고 자식 웨이브가 모두 실패한 연쇄 칸을 복원합니다.</summary>
    /// <param name="center">최초 확산이 발생한 칸입니다.</param>
    /// <param name="spreadPiece">처음 퍼지는 물체입니다.</param>
    /// <param name="heading">최초 충돌의 진행 방향입니다.</param>
    /// <returns>최초 확산에서 실제 확정된 변경이 한 칸 이상이면 true입니다.</returns>
    private bool ResolveWaves(int center, InteractionPiece spreadPiece, CubeEdge heading)
    {
        // 현재 단계의 순회 순서와 원천 목록을 유지하면서 다음 단계의 수집 공간만 비웁니다.
        var batch = new Wave();
        var next = new Wave();
        Spread(next, center, spreadPiece, heading, -1);
        bool rootCommitted = false;
        var pending = new List<(int Tile, InteractionPiece Piece, bool Mobile, List<int> Parents,
            int EventStart, int EventCount)>();
        var activePending = new Dictionary<int, int>();
        var committed = new HashSet<int>();
        var stack = new Stack<int>();

        void CommitSources(List<int> sources)
        {
            // 매 호출에서 스택을 끝까지 비우므로 다음 확정 작업에서 그대로 사용합니다.
            foreach (int source in sources) stack.Push(source);
            while (stack.Count > 0)
            {
                int src = stack.Pop();
                if (src < 0)
                {
                    rootCommitted = true;
                    continue;
                }
                if (!committed.Add(src)) continue;
                var info = pending[src];
                if (activePending.TryGetValue(info.Tile, out int activeId) && activeId == src)
                    activePending.Remove(info.Tile);
                foreach (int parent in info.Parents) stack.Push(parent);
            }
        }

        for (int guard = 0; next.Count > 0 && guard < StageData.CellCount; guard++)
        {
            (batch, next) = (next, batch);
            next.Clear();
            foreach (var pair in batch)
            {
                int tile = pair.Key;
                var (piece, direction, sources) = pair.Value;
                if (Goals[tile] || piece == Blocked || activePending.ContainsKey(tile)) continue;

                var old = Cells[tile];
                int wave = guard + 1;
                int source = sources[0] < 0 ? center : pending[sources[0]].Tile;
                if (old == Hole && IsObstacle(piece))
                {
                    int other = CubeTopology.GetOppositeIndex(tile);
                    if (Cells[other] != Hole || Goals[other] || other == Player) continue;
                    Cells[tile] = Empty;
                    Mobile[tile] = false;
                    Cells[other] = piece;
                    Mobile[other] = false;
                    RecordFall(wave, source, tile, other, piece, direction);
                    CommitSources(sources);
                    continue;
                }

                if (!TryResolveWaveHit(piece, old, out var result, out bool spreads, out bool becomesMobile)) continue;

                if (tile == Player)
                {
                    if (IsObstacle(result))
                    {
                        int back = Advance(tile, direction, out var kbArrival);
                        if (Cells[back] != Empty && !IsTrap(Cells[back])) continue;
                        Knockback = new CubeMovePlan(tile, back, kbArrival);
                        KnockbackDirection = direction;
                        Player = back;
                    }
                    else if (IsItem(result)) continue;
                }

                int start = Events.Count;
                if (IsItem(old))
                    Events.Add(new(wave, InteractionEventKind.ConsumeItem, source, tile, old, piece, result, direction));
                if (spreads)
                {
                    Events.Add(new(wave, InteractionEventKind.Spread, source, tile, old, piece, result, direction));
                    int nodeId = pending.Count;
                    pending.Add((tile, old, Mobile[tile], sources, start, Events.Count - start));
                    activePending[tile] = nodeId;
                    Cells[tile] = result;
                    Mobile[tile] = false;
                    Spread(next, tile, result, direction, nodeId);
                    continue;
                }

                Cells[tile] = result;
                Mobile[tile] = becomesMobile;
                Events.Add(new(wave, ChangeKind(old, result), source, tile, old, piece, result, direction));
                if (becomesMobile)
                    Events.Add(new(wave, InteractionEventKind.SetMobile, source, tile, old, piece, result, direction));
                CommitSources(sources);
            }
        }

        for (int id = pending.Count - 1; id >= 0; id--)
        {
            if (committed.Contains(id)) continue;
            var saved = pending[id];
            // 뒤에서부터 제거하면 앞선 후보의 기록 위치가 유지됩니다.
            Events.RemoveRange(saved.EventStart, saved.EventCount);
            Cells[saved.Tile] = saved.Piece;
            Mobile[saved.Tile] = saved.Mobile;
        }

        return rootCommitted;
    }

    #endregion
}
