using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Mine/place interaction with Godot/Minecraft timing: hold mine,
    /// progress advances over the block's bare-hand break time;
    /// release or target switch resets; 0.25s between held breaks.
    /// Place repeats at 0.30s held (mouse/touch-tap), but gamepad
    /// triggers are exactly one press = one block (Godot v0.2.1).
    /// Touch: tap places at the tap point, hold mines under finger.
    /// </summary>
    public sealed class BlockInteractor : MonoBehaviour
    {
        private const float BreakDelay = 0.25f;
        private const float PlaceRepeat = 0.30f;

        public int SelectedSlot { get; private set; }
        public byte SelectedBlock => Blocks.Hotbar[SelectedSlot];
        public float MineProgress { get; private set; }
        public RayHit CurrentHit { get; private set; }
        public bool ControlEnabled { get; set; }
        /// <summary>Raised after any block edit (autosave/sync hook).</summary>
        public System.Action OnEdit;

        private VoxelWorld _world;
        private PlayerController _player;
        private GameObject _outline;
        private GameObject _highlight;
        private GameObject _crackOverlay;
        private Vector3Int _mineTarget;
        private bool _mining;
        private float _mineElapsed;
        private float _breakCooldown;
        private float _placeCooldown;
        private bool _padMineHeld;
        private bool _padPlaceHeld;
        private bool _padMineArmed;
        private Material _highlightMaterial;

        public void Init(VoxelWorld world, PlayerController player,
                         Material lineMaterial, Material crackMaterial)
        {
            _world = world;
            _player = player;
            _outline = BuildOutline(lineMaterial);
            _highlight = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _highlight.name = "TargetHighlight";
            Destroy(_highlight.GetComponent<Collider>());
            var hr = _highlight.GetComponent<MeshRenderer>();
            var highlightMat = new Material(crackMaterial)
            {
                color = new Color(1f, 1f, 1f, 0.28f),
            };
            _highlightMaterial = highlightMat;
            highlightMat.renderQueue = 3001;
            hr.sharedMaterial = highlightMat;
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _highlight.transform.localScale = Vector3.one * 1.002f;
            _highlight.SetActive(false);

            _crackOverlay = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _crackOverlay.name = "MineProgress";
            Destroy(_crackOverlay.GetComponent<Collider>());
            var renderer = _crackOverlay.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = crackMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _crackOverlay.transform.localScale = Vector3.one * 1.002f;
            _crackOverlay.SetActive(false);
            _outline.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_highlightMaterial != null) Destroy(_highlightMaterial);
        }

        public void SetSelectedSlot(int slot) =>
            SelectedSlot = Mathf.Clamp(slot, 0, Blocks.Hotbar.Length - 1);

        private static GameObject BuildOutline(Material material)
        {
            var root = new GameObject("TargetOutline");
            const float t = 0.02f;
            const float s = 1.004f;
            var edges = new (Vector3 pos, Vector3 scale)[]
            {
                (new Vector3(0,-.5f,-.5f), new Vector3(s,t,t)),
                (new Vector3(0,-.5f, .5f), new Vector3(s,t,t)),
                (new Vector3(0, .5f,-.5f), new Vector3(s,t,t)),
                (new Vector3(0, .5f, .5f), new Vector3(s,t,t)),
                (new Vector3(-.5f,0,-.5f), new Vector3(t,s,t)),
                (new Vector3( .5f,0,-.5f), new Vector3(t,s,t)),
                (new Vector3(-.5f,0, .5f), new Vector3(t,s,t)),
                (new Vector3( .5f,0, .5f), new Vector3(t,s,t)),
                (new Vector3(-.5f,-.5f,0), new Vector3(t,t,s)),
                (new Vector3( .5f,-.5f,0), new Vector3(t,t,s)),
                (new Vector3(-.5f, .5f,0), new Vector3(t,t,s)),
                (new Vector3( .5f, .5f,0), new Vector3(t,t,s)),
            };
            foreach ((Vector3 pos, Vector3 scale) in edges)
            {
                var edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(edge.GetComponent<Collider>());
                edge.transform.SetParent(root.transform, false);
                edge.transform.localPosition = pos;
                edge.transform.localScale = scale;
                var r = edge.GetComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }

        private RayHit CastFromScreen(Vector2 screenPos)
        {
            Ray ray = _player.Eye.ScreenPointToRay(screenPos);
            return VoxelRaycast.Cast(_world.GetBlock, ray.origin, ray.direction,
                                     PlayerController.Reach);
        }

        private void Update()
        {
            if (!ControlEnabled)
            {
                _outline.SetActive(false);
                _highlight.SetActive(false);
                _crackOverlay.SetActive(false);
                _mining = false;
                MineProgress = 0f;
                return;
            }

            // Hotbar selection: digit keys, wheel, D-pad, touch tap.
            for (int i = 0; i < 10; i++)
                if (InputPoller.Pressed("hotbar_" + (i + 1))) SelectedSlot = i;
            if (InputPoller.Pressed("hotbar_next"))
                SelectedSlot = (SelectedSlot + 1) % Blocks.Hotbar.Length;
            if (InputPoller.Pressed("hotbar_prev"))
                SelectedSlot = (SelectedSlot + Blocks.Hotbar.Length - 1) %
                               Blocks.Hotbar.Length;
            if (TouchState.HotbarTapped >= 0)
                SetSelectedSlot(TouchState.HotbarTapped);

            Transform eye = _player.Eye.transform;
            CurrentHit = VoxelRaycast.Cast(_world.GetBlock, eye.position,
                                           eye.forward, PlayerController.Reach);
            // Touch mining targets the block under the finger.
            RayHit touchHit = default;
            bool touchTarget = TouchState.Mining;
            if (touchTarget)
                touchHit = CastFromScreen(TouchState.MineScreenPos);

            RayHit shownHit = touchTarget && touchHit.Hit ? touchHit : CurrentHit;
            bool hasTarget = shownHit.Hit && shownHit.Normal != Vector3Int.zero;
            string marking = InputPoller.Settings != null
                ? InputPoller.Settings.targetMarking : "auto";
            bool useHighlight = marking == "highlight" ||
                                (marking == "auto" && TouchState.Active);
            _outline.SetActive(hasTarget && marking != "off" && !useHighlight);
            _highlight.SetActive(hasTarget && marking != "off" && useHighlight);
            if (hasTarget)
            {
                var pos = new Vector3(shownHit.Block.x, shownHit.Block.y,
                                      shownHit.Block.z) + Vector3.one * 0.5f;
                _outline.transform.position = pos;
                _highlight.transform.position = pos;
            }

            _breakCooldown -= Time.deltaTime;
            _placeCooldown -= Time.deltaTime;

            // Gate by spec device, not by action: mouse specs need
            // pointer lock, key/pad specs work unlocked, so rebinding
            // mine/place to any device keeps it live.
            bool mouseActive = _player.PointerLocked &&
                               !_player.SuppressMineUntilRelease;
            bool padMine = InputPoller.HeldByCategory(
                "mine", InputPoller.SpecCategory.Pad);
            bool padPlace = InputPoller.HeldByCategory(
                "place", InputPoller.SpecCategory.Pad);
            bool padMinePressed = padMine && !_padMineHeld;
            bool padPlacePressed = padPlace && !_padPlaceHeld;
            _padMineHeld = padMine;
            _padPlaceHeld = padPlace;
            // One pad press = one block: armed on press, disarmed by
            // a break or by releasing. Losing the target for a frame
            // does not disarm.
            if (padMinePressed) _padMineArmed = true;
            if (!padMine) _padMineArmed = false;

            bool mineHeld =
                (mouseActive && InputPoller.HeldByCategory(
                    "mine", InputPoller.SpecCategory.Mouse)) ||
                InputPoller.HeldByCategory(
                    "mine", InputPoller.SpecCategory.Key) ||
                TouchState.Mining || padMine;
            RayHit mineHit = TouchState.Mining ? touchHit : CurrentHit;
            bool mineHasTarget = mineHit.Hit &&
                                 mineHit.Normal != Vector3Int.zero;
            bool padGate = !padMine || _padMineArmed;
            if (mineHeld && mineHasTarget && mineHit.Block.y > 0 &&
                _breakCooldown <= 0f && padGate)
            {
                if (!_mining || _mineTarget != mineHit.Block)
                {
                    _mining = true;
                    _mineTarget = mineHit.Block;
                    _mineElapsed = 0f;
                }
                _mineElapsed += Time.deltaTime;
                float needed = Blocks.BreakSeconds(mineHit.Id);
                MineProgress = Mathf.Clamp01(_mineElapsed / needed);
                if (_mineElapsed >= needed)
                {
                    _world.SetBlockAndRemesh(mineHit.Block.x, mineHit.Block.y,
                                             mineHit.Block.z, Blocks.Air);
                    OnEdit?.Invoke();
                    _mining = false;
                    MineProgress = 0f;
                    _breakCooldown = BreakDelay;
                    if (padMine) _padMineArmed = false;
                }
            }
            else
            {
                _mining = false;
                MineProgress = 0f;
            }
            _crackOverlay.SetActive(_mining && MineProgress > 0f);
            if (_crackOverlay.activeSelf)
                _crackOverlay.transform.position =
                    new Vector3(_mineTarget.x, _mineTarget.y, _mineTarget.z) +
                    Vector3.one * 0.5f;

            // Placing: mouse/key hold repeat, pad one-press, touch tap.
            bool placeHeld =
                (mouseActive && InputPoller.HeldByCategory(
                    "place", InputPoller.SpecCategory.Mouse)) ||
                InputPoller.HeldByCategory(
                    "place", InputPoller.SpecCategory.Key);
            if (placeHeld && hasTarget && _placeCooldown <= 0f)
            {
                if (TryPlace(CurrentHit)) _placeCooldown = PlaceRepeat;
            }
            if (padPlacePressed && hasTarget)
                TryPlace(CurrentHit);
            if (TouchState.PlaceTapped)
            {
                RayHit tapHit = CastFromScreen(TouchState.PlaceScreenPos);
                if (tapHit.Hit && tapHit.Normal != Vector3Int.zero)
                    TryPlace(tapHit);
            }
        }

        private bool TryPlace(RayHit hit)
        {
            Vector3Int cell = hit.Block + hit.Normal;
            if (cell.y < 0 || cell.y >= TerrainGenerator.WorldHeight) return false;
            byte existing = _world.GetBlock(cell.x, cell.y, cell.z);
            var cellBounds = new Bounds(
                new Vector3(cell.x, cell.y, cell.z) + Vector3.one * 0.5f,
                Vector3.one);
            if ((existing == Blocks.Air || existing == Blocks.Water) &&
                !cellBounds.Intersects(_player.PlayerBounds))
            {
                _world.SetBlockAndRemesh(cell.x, cell.y, cell.z, SelectedBlock);
                OnEdit?.Invoke();
                return true;
            }
            return false;
        }

    }
}
