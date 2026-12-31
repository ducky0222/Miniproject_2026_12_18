using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>맵 한 개에 속하는 웨이브 재생과 표시용 인스턴스의 수명을 관리합니다.</summary>
public sealed partial class PlayableCubemap
{
    #region Constants and Fields

    // 씬에 별도 컴포넌트를 추가하지 않아도 맵별로 시간을 설정할 수 있습니다.
    [SerializeField, Tooltip("맵 상호작용의 단계별 연출과 재생 시간입니다.")]
    private InteractionVisualPlayer _visualPlayer = new();

    #endregion

    #region Public Properties

    /// <summary>이동과 NPC 시작을 잠가야 하는 동안 true입니다.</summary>
    public bool IsInteractionPlaying => _visualPlayer.IsPlaying;
    /// <summary>최초 충돌은 0이고 재생 중이 아니면 -1입니다.</summary>
    public int InteractionWave => _visualPlayer.CurrentWave;
    /// <summary>논리 보드를 확정한 뒤 첫 웨이브 직전에 알립니다.</summary>
    public event Action InteractionStarted;
    /// <summary>현재 면에서 재생할 단계 번호를 알립니다.</summary>
    public event Action<int> InteractionWaveStarted;
    /// <summary>최종 표시와 입력 복구가 끝나면 알립니다. 뒤로가기 등 취소는 제외합니다.</summary>
    public event Action InteractionCompleted;

    #endregion

    #region Private Methods

    /// <summary>구독자가 시작 알림에서 즉시 취소하는 경우도 허용합니다.</summary>
    private void StartInteraction()
    {
        if (_visualPlayer.PlayerFill.HasValue || _visualPlayer.SouthFill.HasValue)
            _visualPlayer.FillCompleted += OnFillCompleted;
        InteractionStarted?.Invoke();
        if (IsInteractionPlaying) _visualPlayer.Tick(this, 0f);
    }

    /// <summary>새 보드가 덮어쓰기 전에 이전 화면의 연출과 대여를 정리합니다.</summary>
    private void CancelInteraction()
    {
        _visualPlayer.FillCompleted -= OnFillCompleted;
        _visualPlayer.Stop(this);
    }

    /// <summary>최종 상태까지 건너뛰고 보드 관찰자에게 한 번만 알립니다.</summary>
    public void CompleteInteraction() => EndInteraction(skipped: true);

    /// <summary>정상 재생은 상승을 이어가고 건너뛴 경우에는 동결 전에 최종 높이와 수면을 맞춥니다.</summary>
    /// <param name="skipped">일시정지나 화면 전환으로 남은 연출을 생략하면 true입니다.</param>
    private void EndInteraction(bool skipped)
    {
        if (!IsInteractionPlaying) return;
        CancelInteraction();
        FinishKnockback(snap: skipped);
        SyncObjectsInstant(_interaction, false);
        if (!_interaction.HasKnockback) SyncPlayerTrapFeedback(snap: skipped);
        CommitBoard();
        InteractionCompleted?.Invoke();
    }

    #endregion

    /// <summary>게임 데이터는 변경하지 않고 보이는 칸만 퇴장, 등장, 대기 순으로 갱신합니다.</summary>
    [Serializable]
    private sealed class InteractionVisualPlayer
    {
        #region Constants and Fields

        [SerializeField, Tooltip("끄면 기존처럼 이동 완료와 동시에 결과를 표시합니다.")]
        private bool _enableInteractionAnimation = true;
        [SerializeField, Min(0), Tooltip("최초 충돌 시간(초). 0이면 즉시 반영합니다.")]
        private float _reactionDuration = 0.25f;
        [SerializeField, Min(0), Tooltip("각 연쇄 단계의 시간(초). 같은 단계는 동시에 재생합니다.")]
        private float _waveDuration = 0.18f;
        [SerializeField, Min(0), Tooltip("보이는 두 단계 사이의 간격(초)입니다.")]
        private float _waveInterval = 0.03f;
        // 원소 사용 클립은 장애물 반응과 동시에 시작하고 퇴장 구간 안에 끝냅니다.
        [SerializeField, Min(0), Tooltip("원소 사용 클립의 최대 재생 시간(초)입니다. 퇴장 구간이 짧으면 그 길이에 맞춥니다.")]
        private float _itemReleaseDuration = 0.5f;
        [SerializeField, Min(0), Tooltip("퇴장 구간 안에서 장애물이 낙하하는 최대 시간(초)입니다.")]
        private float _holeFallDuration = 0.25f;
        // 함정이 작아지는 동안 그림 중심이 아래로 이동하는 거리를 보정합니다.
        [Header("바위 침강 연출")]
        [SerializeField, Min(0f), Tooltip("바위가 아래로 이동하는 최대 거리입니다. 0이면 위치 보정을 끕니다.")]
        private float _rockSinkOffsetY = 0.19f;
        // 두 함정의 소멸 프레임에서 측정한 중심 이동량을 0~1로 환산했습니다.
        [SerializeField, Tooltip("가로축은 퇴장 진행률, 세로축은 아래로 이동할 거리의 비율입니다.")]
        private AnimationCurve _rockSinkCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0.4f),
            new Keyframe(0.25f, 0.14f, 0.68f, 0.68f),
            new Keyframe(0.50f, 0.34f, 1f, 1f),
            new Keyframe(0.75f, 0.65f, 1.55f, 1.55f),
            new Keyframe(0.83f, 0.81f, 1.5f, 1.5f),
            new Keyframe(1f, 1f, 1.1f, 0f));
        // 연출 길이가 바뀌어도 동일한 성장 비율에서 밀려납니다.
        [SerializeField, Range(0f, 1f), Tooltip("장애물 생성 중 넉백 시작 비율입니다. 0은 생성 시작, 1은 생성 완료입니다.")]
        private float _knockbackStartRatio = 0.2f;
        // 현재 등장 구간의 남은 시간에서 넉백 경과 시간을 계산합니다.
        private bool _knockbackWave;
        private float _knockbackWindow;

        // 밀린 마지막 물체는 칸에서 분리하고 나머지 퇴장 대상은 해당 칸에서 끝까지 유지합니다.
        private MapObject _pushed;
        private readonly List<InteractionEvent> _hits = new();
        private readonly HashSet<int> _waiting = new();
        private readonly HashSet<MapObject> _active = new();
        // 확산으로 들어온 장애물은 실제 출발 인스턴스가 없어 연출 동안만 대여합니다.
        private readonly List<MapObject> _incoming = new();
        private enum Phase { Begin, Exit, Hole, Enter }
        private Phase _phase;
        private int _first, _end;
        private float _remaining, _holeSeconds, _enterSeconds;

        #endregion

        #region Public Methods

        public bool IsPlaying => _hits.Count != 0;
        public int CurrentWave => IsPlaying ? _hits[_first].Wave : -1;

        /// <summary>발밑에 생성될 함정입니다. 생성 완료 또는 중단 후에는 null입니다.</summary>
        public InteractionEvent? PlayerFill { get; private set; }
        /// <summary>도착 면에서 화면 아래 인접 칸에 생성될 물웅덩이입니다. 대기할 필요가 없으면 null입니다.</summary>
        public InteractionEvent? SouthFill { get; private set; }
        /// <summary>발밑 또는 인접 수면의 생성 완료를 알립니다. 동시에 끝나면 발밑 이벤트로 함께 갱신합니다.</summary>
        public event Action<InteractionEvent> FillCompleted;

        /// <summary>이동 전에 발밑과 물가의 생성 단계를 기록해 회전 중에도 같은 표시 기준을 사용합니다.</summary>
        /// <param name="board">밀기와 연쇄 판정을 마친 이동 결과입니다.</param>
        /// <param name="tile">플레이어가 이동하는 칸 번호입니다.</param>
        /// <param name="orientation">이동 완료 후 도착 면의 화면 방향입니다.</param>
        public void TrackFills(InteractionBoard board, int tile, CubeOrientation orientation)
        {
            ClearFills();
            if (!_enableInteractionAnimation || board.HasKnockback || board.Player != tile || board.Events.Count == 0) return;
            int south = SouthTile(tile, orientation);
            foreach (var hit in board.Events)
            {
                if (hit.Tile != tile && hit.Tile != south) continue;
                if (hit.AfterPiece != board.Cells[hit.Tile] || Duration(hit.Wave) <= 0f ||
                    !InteractionVisualResolver.ChangesTile(hit) ||
                    InteractionVisualResolver.Enter(hit) != MapObjectAnimationType.Fill) continue;
                if (hit.Tile == tile && hit.Wave > 0) PlayerFill = hit;
                else if (hit.Tile == south && hit.AfterPiece == InteractionPiece.Puddle) SouthFill = hit;
            }
        }

        /// <summary>즉시 배치하거나 재생을 취소할 때 이전 이동의 표시 보류를 해제합니다.</summary>
        public void ClearFills()
        {
            PlayerFill = null;
            SouthFill = null;
        }

        /// <summary>보이는 면의 확정 이벤트를 고르고 나머지 칸의 배치를 즉시 끝냅니다.</summary>
        public bool Prepare(PlayableCubemap map, List<InteractionEvent> events)
        {
            if (!_enableInteractionAnimation || !map.isActiveAndEnabled || events.Count == 0) return false;
            foreach (var hit in events)
            {
                if (CubeBoard.FaceOf(hit.Tile) != map.CurrentFace || !InteractionVisualResolver.ChangesTile(hit)) continue;
                _hits.Add(hit);
                _waiting.Add(hit.Tile);
            }
            if (!IsPlaying) return false;

            var root = _hits[0];
            if (root.Wave == 0 && map._interaction.Pushed.Count > 0)
            {
                int source = map._interaction.Pushed[^1];
                if (CubeBoard.FaceOf(source) == map.CurrentFace && source == root.SourceTile)
                {
                    _pushed = map._objects[source];
                    map._objects[source] = null;
                    if (_pushed)
                    {
                        _pushed.transform.localPosition = LocalPosition(root.Tile);
                        _pushed.Renderer.sortingOrder++;
                    }
                }
            }
            for (int i = 0; i < map._objects.Length; i++)
            {
                if (!_waiting.Contains(i))
                    map.SyncTile(i, map._interaction.Cells[i], map._interaction.Mobile[i]);
            }
            _waiting.Clear();
            _first = 0;
            _phase = Phase.Begin;
            _remaining = 0;
            return true;
        }

        /// <summary>각 단계의 남은 시간을 소비하며 0초 구간은 같은 프레임에 마칩니다.</summary>
        public void Tick(PlayableCubemap map, float seconds)
        {
            _remaining -= seconds;
            if (_phase == Phase.Enter && _knockbackWave) UpdateKnockback(map);
            while (IsPlaying && _remaining <= 0f)
            {
                switch (_phase)
                {
                    case Phase.Begin:
                        BeginWave(map);
                        break;
                    case Phase.Exit:
                        ShowHoleStage(map);
                        break;
                    case Phase.Hole:
                        EnterWave(map);
                        break;
                    case Phase.Enter:
                        FinishClips();
                        CompleteFills();
                        if (_end == _hits.Count || map._knockbackEntered)
                        {
                            map.EndInteraction(skipped: false);
                            return;
                        }
                        _remaining += Duration(CurrentWave) > 0 && Duration(_hits[_end].Wave) > 0 ? _waveInterval : 0;
                        _first = _end;
                        _phase = Phase.Begin;
                        break;
                }
            }
        }

        /// <summary>게임 상태와 무관하게 현재 재생과 임시 대여를 해제합니다.</summary>
        public void Stop(PlayableCubemap map)
        {
            ClearFills();
            if (!IsPlaying) return;
            _hits.Clear();
            _knockbackWave = false;
            FinishClips();
            ReleasePushed(map);
        }

        #endregion

        #region Private Methods

        /// <summary>최초 충돌과 추가 반응의 시간을 구분합니다.</summary>
        private float Duration(int wave) => wave == 0 ? _reactionDuration : _waveDuration;

        /// <summary>같은 단계에서 완성된 두 칸을 먼저 공개한 뒤 한 번만 반사 상태를 갱신합니다.</summary>
        private void CompleteFills()
        {
            var player = PlayerFill?.Wave == CurrentWave ? PlayerFill : null;
            var south = SouthFill?.Wave == CurrentWave ? SouthFill : null;
            if (player.HasValue) PlayerFill = null;
            if (south.HasValue) SouthFill = null;
            if ((player ?? south) is InteractionEvent fill) FillCompleted?.Invoke(fill);
        }

        /// <summary>같은 단계의 기존 물체를 동시에 퇴장시킵니다.</summary>
        private void BeginWave(PlayableCubemap map)
        {
            var root = _hits[_first];
            bool exit = _pushed;
            bool hole = false;
            bool enter = false;
            _end = _first;
            while (_end < _hits.Count && _hits[_end].Wave == root.Wave)
            {
                var hit = _hits[_end++];
                exit |= InteractionVisualResolver.Exit(hit, hit.BeforePiece).HasValue;
                exit |= NeedsIncoming(hit);
                hole |= InteractionVisualResolver.HoleStage(hit).HasValue;
                enter |= InteractionVisualResolver.Enter(hit).HasValue;
            }
            float duration = Duration(root.Wave);
            // 중간 연출을 추가해도 설정한 웨이브 총 길이는 유지합니다.
            int parts = (exit ? 1 : 0) + (hole ? 1 : 0) + (enter ? 1 : 0);
            float slice = duration / Mathf.Max(1, parts);
            float seconds = exit ? slice : 0f;
            _holeSeconds = hole ? slice : 0f;
            _enterSeconds = enter ? slice : 0f;
            _remaining += seconds;
            _phase = Phase.Exit;
            if (seconds > 0f)
            {
                if (_pushed) Exit(_pushed, root, root.SourcePiece, seconds);
                for (int i = _first; i < _end; i++)
                {
                    var hit = _hits[i];
                    Exit(map._objects[hit.Tile], hit, hit.BeforePiece, seconds);
                    if (!NeedsIncoming(hit)) continue;
                    var incoming = map._objectPool.Get(map.DefinitionFor(hit.SourcePiece),
                        map._faces[(int)map.CurrentFace], LocalPosition(hit.Tile));
                    _incoming.Add(incoming);
                    incoming.transform.rotation = Quaternion.identity;
                    incoming.Renderer.sortingOrder++;
                    Exit(incoming, hit, hit.SourcePiece, seconds);
                }
            }
            map.NotifyWave(root.Wave);
        }

        /// <summary>추가 생성된 장애물이 도착과 동시에 사라질 경우에만 임시 표시합니다.</summary>
        private static bool NeedsIncoming(InteractionEvent hit) =>
            hit.Wave > 0 && InteractionBoard.IsObstacle(hit.SourcePiece) &&
            InteractionVisualResolver.Exit(hit, hit.SourcePiece).HasValue;

        /// <summary>퇴장 시각 효과를 해당 웨이브의 시간 안에 제한합니다.</summary>
        private void Exit(MapObject item, InteractionEvent hit, InteractionPiece piece, float seconds)
        {
            var type = InteractionVisualResolver.Exit(hit, piece);
            if (!item || !item.Visual || !type.HasValue) return;
            if (type == MapObjectAnimationType.ConsumeItem) seconds = Mathf.Min(seconds, _itemReleaseDuration);
            if (type == MapObjectAnimationType.HoleFall) seconds = Mathf.Min(seconds, _holeFallDuration);
            _active.Add(item);
            if (piece == InteractionPiece.Rock && type == MapObjectAnimationType.Sink &&
                hit.BeforePiece is InteractionPiece.Puddle or InteractionPiece.Pit && _rockSinkOffsetY > 0f)
                item.Visual.PlayRockSink(seconds, _rockSinkOffsetY, _rockSinkCurve);
            else
                item.Visual.PlayExit(type.Value, seconds);
        }

        /// <summary>흙 소모 또는 직접 낙하가 끝난 뒤 입구에 이미 있는 구멍만 닫습니다.</summary>
        private void ShowHoleStage(PlayableCubemap map)
        {
            ReleasePushed(map);
            _phase = Phase.Hole;
            if (_holeSeconds <= 0f) return;
            _remaining += _holeSeconds;
            for (int i = _first; i < _end; i++)
            {
                var hit = _hits[i];
                var type = InteractionVisualResolver.HoleStage(hit);
                if (!type.HasValue) continue;
                var hole = map._objects[hit.Tile];
                if (!hole || !hole.Visual) continue;
                _active.Add(hole);
                hole.Visual.PlayExit(type.Value, _holeSeconds);
            }
        }

        /// <summary>기존 대여를 정리한 뒤 이 단계에서 확정된 모습으로 교체합니다.</summary>
        private void EnterWave(PlayableCubemap map)
        {
            FinishClips();
            _knockbackWave = false;
            for (int i = _first; i < _end; i++)
            {
                var hit = _hits[i];
                map.SyncTile(hit.Tile, hit.AfterPiece, map._interaction.Mobile[hit.Tile]);
                if (!map._knockbackStarted && map._knockbackDuration > 0f && _enterSeconds > 0f &&
                    hit.Tile == map._interaction.Knockback.Start && InteractionBoard.IsObstacle(hit.AfterPiece))
                    _knockbackWave = true;
                var item = map._objects[hit.Tile];
                var type = InteractionVisualResolver.Enter(hit);
                if (!item || !item.Visual || !type.HasValue || _enterSeconds <= 0f) continue;
                _active.Add(item);
                item.Visual.PlaySpawn(type.Value, _enterSeconds);
            }
            _phase = Phase.Enter;
            if (!_knockbackWave)
            {
                _remaining += _enterSeconds;
                return;
            }

            // 성장과 넉백을 겹쳐 재생하되 더 긴 쪽이 끝나야 다음 단계로 넘어갑니다.
            float delay = _enterSeconds * Mathf.Clamp01(_knockbackStartRatio);
            _knockbackWindow = Mathf.Max(_enterSeconds - delay, map._knockbackDuration + map._knockbackRotationTime);
            _remaining += delay + _knockbackWindow;
            UpdateKnockback(map);
        }

        /// <summary>프레임이 시작 시점을 지나쳤다면 초과한 시간만큼 즉시 보간합니다.</summary>
        private void UpdateKnockback(PlayableCubemap map)
        {
            float elapsed = _knockbackWindow - _remaining;
            if (elapsed < 0f) return;
            float total = map._knockbackDuration + map._knockbackRotationTime;
            map.AnimateKnockback(Mathf.Min(elapsed, total));
            if (elapsed < total) return;
            map._player.EndMapMotion();
            _knockbackWave = false;
        }

        /// <summary>중간에 건너뛴 코루틴이 다음 배치까지 남지 않도록 정리합니다.</summary>
        private void FinishClips()
        {
            foreach (var item in _active)
                if (item && item.Visual) item.Visual.PlayIdle();
            _active.Clear();
        }

        /// <summary>보드 참조와 분리한 밀기 대상을 한 번만 돌려줍니다.</summary>
        private void ReleasePushed(PlayableCubemap map)
        {
            foreach (var item in _incoming)
            {
                _active.Remove(item);
                if (item && map._objectPool) map._objectPool.Release(item);
            }
            _incoming.Clear();
            _active.Remove(_pushed);
            if (_pushed && map._objectPool) map._objectPool.Release(_pushed);
            _pushed = null;
        }

        #endregion
    }

    /// <summary>동일 웨이브의 퇴장 준비가 끝난 시점에 알립니다.</summary>
    private void NotifyWave(int wave) => InteractionWaveStarted?.Invoke(wave);
}
