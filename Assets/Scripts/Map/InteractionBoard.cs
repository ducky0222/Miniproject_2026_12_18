using System.Collections.Generic;
using static InteractionPiece;
using static CubeBoard;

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
    // 서로 연결된 두 구멍의 인덱스이며 미지정 값은 -1입니다.
    internal int HoleA = -1, HoleB = -1;
    // 밀기 연출에 사용할 출발 칸을 플레이어와 가까운 순서로 기록합니다.
    internal readonly List<int> Pushed = new();
    // 같은 단계의 확산 후보를 도착 칸별로 합쳐 충돌을 판정합니다.
    private readonly Dictionary<int, (InteractionPiece Piece, CubeEdge Direction, int Source)> _wave = new();

    #endregion

    #region Public Methods

    /// <summary>원본을 유지한 채 복사본에서 한 걸음과 연쇄 반응을 계산합니다.</summary>
    /// <param name="direction">출발 면 기준 진행 방향입니다.</param>
    /// <param name="move">성공한 경우에만 사용할 이동 경로입니다. 밀린 칸은 반환 보드의 Pushed에 있습니다.</param>
    /// <returns>성공하면 다음 보드, 이동이나 반응이 막히면 null입니다.</returns>
    internal InteractionBoard Plan(CubeEdge direction, out CubeMovePlan move)
    {
        int target = Advance(Player, direction, out var arrival);
        move = new CubeMovePlan(Player, target, arrival);
        var next = new InteractionBoard { Player = target, HoleA = HoleA, HoleB = HoleB };
        Cells.CopyTo(next.Cells, 0);
        Mobile.CopyTo(next.Mobile, 0);
        Goals.CopyTo(next.Goals, 0);
        if (Cells[target] == Empty || IsTrap(Cells[target])) return next;
        if (!IsItem(Cells[target]) && !Mobile[target]) return null;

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
        var result = Result(piece, target);
        if (result == Blocked) return false;
        if (piece == Wind)
        {
            if (Mobile[index]) return false;

            Mobile[index] = true;
            return true;
        }
        if (target == Hole)
        {
            var other = index == HoleA ? HoleB : index == HoleB ? HoleA : -1;
            if (other < 0 || other == index || Cells[other] != Hole) return false;
            Cells[other] = IsItem(piece) ? Empty : piece;
            Mobile[other] = !IsItem(piece);
            if (!IsItem(piece)) result = Empty;
        }
        if (result == target)
        {
            Spread(index, target, heading, -1);
            return ResolveWaves();
        }
        Cells[index] = result;
        Mobile[index] = false;
        return true;
    }

    /// <summary>다음 단계의 확산 후보를 모으고 서로 다른 종류가 겹친 칸을 차단합니다.</summary>
    /// <param name="center">확산 중심 칸입니다.</param>
    /// <param name="piece">퍼질 물체의 종류입니다.</param>
    /// <param name="direction">확산 축을 정할 진행 방향입니다.</param>
    /// <param name="source">성공 시 복원 대상에서 뺄 칸이며 최초 확산에서는 -1입니다.</param>
    private void Spread(int center, InteractionPiece piece, CubeEdge direction, int source)
    {
        for (var n = 0; n < 4; n++)
        {
            if (piece == Ice && n % 2 == 0 || piece == Tree && n % 2 == 1) continue;
            var tile = Advance(center, (CubeEdge)(((int)direction + n) & 3), out var arrival);
            if (_wave.TryGetValue(tile, out var existing))
            {
                if (existing.Piece != piece) _wave[tile] = (Blocked, arrival, -1);
                continue;
            }
            _wave.Add(tile, (piece, arrival, source));
        }
    }

    /// <summary>확산을 단계별로 적용하고 후속 확산에 실패한 물 칸을 복원합니다.</summary>
    /// <returns>한 칸 이상에 결과를 적용했으면 true입니다.</returns>
    private bool ResolveWaves()
    {
        bool success = false;
        var pending = new Dictionary<int, InteractionPiece>();
        while (_wave.Count > 0)
        {
            var batch = new Dictionary<int, (InteractionPiece Piece, CubeEdge Direction, int Source)>(_wave);
            _wave.Clear();
            var previous = pending;
            pending = new Dictionary<int, InteractionPiece>();
            foreach (var pair in batch)
            {
                int tile = pair.Key;
                var (piece, direction, source) = pair.Value;
                if (Goals[tile] || piece == Blocked || previous.ContainsKey(tile)) continue;
                var old = Cells[tile];
                if (old != Empty && !IsItem(old)) continue;
                var result = old == Empty ? piece : Result(old, piece);
                if (result == Blocked) continue;
                if (tile == Player && !IsTrap(result) && result != Empty && !IsItem(result))
                {
                    int back = Advance(tile, direction, out _);
                    if (Cells[back] != Empty && !IsTrap(Cells[back])) continue;
                    Player = back;
                }
                if (old == Water && result == piece)
                {
                    pending[tile] = old;
                    Spread(tile, piece, direction, tile);
                }
                Cells[tile] = result;
                Mobile[tile] = old == Wind;
                if (source >= 0) previous.Remove(source);
                success = true;
            }
            foreach (var failed in previous) Cells[failed.Key] = failed.Value;
        }
        return success;
    }

    #endregion
}
