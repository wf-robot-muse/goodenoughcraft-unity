using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Intentional digging state machine (Wade 2026-12-17,
    /// Option B): hold digs ONE locked block with crack
    /// progress over its short per-material dig time
    /// (Blocks.DigSeconds). No instant break, no sweep:
    /// after a break the hold is spent — holding/sweeping
    /// breaks nothing more until release and re-hold.
    /// Release cancels (progress resets). Touch digs lock
    /// the target so finger drift (&lt;=48px, TouchControls)
    /// keeps digging the same block; desktop/pad aim moving
    /// to a different block restarts progress on the new
    /// block (still one break per hold). Bedrock layer
    /// (y=0) and unmineable blocks never dig, and aiming a
    /// hold at one consumes the hold until release.
    /// Pure logic, unit-tested (DigDriftTests).
    /// </summary>
    public sealed class DigSession
    {
        public enum Event { None, Hit, Broke }

        private enum State { Idle, Digging, Spent, Blocked }

        /// <summary>Hit tick cadence while digging (matches
        /// the 0.28s held-block chop cycle).</summary>
        public const float HitTickSeconds = 0.28f;

        private State _state = State.Idle;
        private float _elapsed;
        private float _nextHitAt;

        public Vector3Int Target { get; private set; }
        public byte BlockId { get; private set; }
        public bool Digging => _state == State.Digging;
        /// <summary>True once this hold broke its block (or
        /// was aimed at an unbreakable one): nothing more
        /// digs until release.</summary>
        public bool Spent =>
            _state == State.Spent || _state == State.Blocked;
        public float Progress => Digging
            ? Mathf.Clamp01(_elapsed / Blocks.DigSeconds(BlockId))
            : 0f;

        /// <summary>Crack overlay stage 0..9 for a progress
        /// fraction; -1 = no overlay.</summary>
        public static int CrackStage(float progress) =>
            progress <= 0f ? -1
            : Mathf.Clamp(Mathf.FloorToInt(progress * 10f), 0, 9);

        public void Reset()
        {
            _state = State.Idle;
            _elapsed = 0f;
            BlockId = Blocks.Air;
        }

        /// <summary>
        /// Advance one frame. lockTarget (touch): the first
        /// targeted block stays locked whatever the ray hits
        /// afterwards (drift/sweep within the radius digs the
        /// locked block, never a neighbour). Returns Hit on
        /// dig start and each chop tick, Broke the frame the
        /// dig time completes (caller removes Target).
        /// </summary>
        public Event Update(float dt, bool held, bool hasTarget,
                            Vector3Int target, byte blockId,
                            bool lockTarget)
        {
            if (!held)
            {
                Reset();
                return Event.None;
            }
            if (Spent) return Event.None;

            if (_state == State.Idle)
            {
                if (!hasTarget) return Event.None;
                if (target.y <= 0 ||
                    float.IsPositiveInfinity(Blocks.DigSeconds(blockId)))
                {
                    // Aimed at bedrock/water/air: hold consumed.
                    _state = State.Blocked;
                    return Event.None;
                }
                Target = target;
                BlockId = blockId;
                _elapsed = 0f;
                _nextHitAt = HitTickSeconds;
                _state = State.Digging;
                return Advance(dt, hitOnStart: true);
            }

            // Digging.
            if (!lockTarget)
            {
                if (!hasTarget)
                {
                    // Aim left all blocks: progress lost, hold
                    // can start again on a new block (desktop).
                    Reset();
                    return Event.None;
                }
                if (target != Target)
                {
                    // Retarget restarts progress from zero;
                    // bedrock retarget consumes the hold.
                    if (target.y <= 0 ||
                        float.IsPositiveInfinity(
                            Blocks.DigSeconds(blockId)))
                    {
                        _state = State.Blocked;
                        return Event.None;
                    }
                    Target = target;
                    BlockId = blockId;
                    _elapsed = 0f;
                    _nextHitAt = HitTickSeconds;
                    return Advance(dt, hitOnStart: true);
                }
            }
            return Advance(dt, hitOnStart: false);
        }

        private Event Advance(float dt, bool hitOnStart)
        {
            _elapsed += Mathf.Max(0f, dt);
            if (_elapsed >= Blocks.DigSeconds(BlockId))
            {
                _state = State.Spent;
                return Event.Broke;
            }
            if (hitOnStart) return Event.Hit;
            if (_elapsed >= _nextHitAt)
            {
                _nextHitAt += HitTickSeconds;
                return Event.Hit;
            }
            return Event.None;
        }
    }
}
