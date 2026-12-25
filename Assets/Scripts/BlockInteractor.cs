using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Mine/place interaction — intentional digging
    /// (Wade 2026-12-17, Option B): hold past the 0.12s
    /// touch threshold (or hold mouse/key/pad mine) digs
    /// ONE locked block with crack progress over its short
    /// per-material dig time (Blocks.DigSeconds: soft
    /// 0.25s, wood 0.4s, stone/cobble/ore 0.8s, glass
    /// 0.15s). No instant break, no sweep: after a break
    /// the hold is spent until release and re-hold.
    /// Release cancels; touch drift <=48px keeps digging
    /// the locked target. Touch: tap places at the tap
    /// point (0.10s buffer).
    /// </summary>
    [DefaultExecutionOrder(10)] // after PlayerController look/move
    public sealed class BlockInteractor : MonoBehaviour
    {
        /// <summary>Target highlight fill alpha (fix round 4:
        /// Wade liked the old highlight look). Old auto fill was
        /// 0.28 (whitened the block, "weird highlighting"); round 3
        /// removed it entirely. Restored at 0.16 WITH the outline,
        /// so the block reads highlighted but texture stays
        /// visible.</summary>
        public const float HighlightAlpha = 0.16f;
        /// <summary>Held place repeat 0.18s (Minecraft use-
        /// repeat is 4 ticks = 0.20s; 0.18 keeps the proven
        /// low-latency feel from the dig/place rounds).
        /// Digging stays intentional one-block, unchanged.</summary>
        public const float PlaceRepeatSeconds = 0.18f;
        /// <summary>Held-block opacity (Wade 2026-12-15: block
        /// helps but make it more transparent so he can see
        /// through it and it is less distracting). 0.60 keeps
        /// the selected block readable while the world shows
        /// through.</summary>
        public const float HeldBlockAlpha = 0.60f;

        private int _hotbarTapSeen;
        private int _placeTapSeen;
        private const float PlaceRepeat = PlaceRepeatSeconds;
        private readonly DigSession _dig = new DigSession();

        public int SelectedSlot { get; private set; }
        public byte SelectedBlock =>
            Blocks.HotbarBlock(InputPoller.Settings, SelectedSlot);
        /// <summary>Harness: total blocks placed.</summary>
        public int BlocksPlacedCount { get; private set; }
        private int _pickPressSeen;
        public float MineProgress => _dig.Progress;
        /// <summary>Harness: crack stage shown (-1 = none).</summary>
        public int CrackStageShown =>
            _dig.Digging ? DigSession.CrackStage(_dig.Progress) : -1;
        /// <summary>Harness/test diagnostic: total blocks broken.</summary>
        public int BlocksBrokenCount { get; private set; }
        public byte LastBrokenId { get; private set; }
        public RayHit CurrentHit { get; private set; }
        public bool ControlEnabled { get; set; }
        /// <summary>Raised after any block edit (autosave/sync hook).</summary>
        public System.Action OnEdit;
        // Loop 5 juice/audio hooks (block id, world centre pos).
        public System.Action<byte, Vector3> OnMineHit;
        public System.Action<byte, Vector3> OnBlockBroken;
        public System.Action<byte, Vector3> OnBlockPlaced;

        /// <summary>Swing curve (unit-tested): phase 0..1 maps to
        /// held-block pitch degrees, Minecraft-like chop.</summary>
        public static float SwingAngle(float phase)
        {
            float p = Mathf.Clamp01(phase);
            float ease = Mathf.Sin(p * Mathf.PI);
            return -ease * 58f;
        }
        public float SwingPhase => _swing;
        /// <summary>Harness: force a mid-swing pose for screenshots.</summary>
        public void DebugSwing(float phase)
        {
            // phase < 0 releases the hold. Held because harness
            // frame times (software rendering) would otherwise
            // advance the one-shot past completion before a shot.
            _swingHeld = phase >= 0f;
            if (_swingHeld) _swing = Mathf.Clamp01(phase);
        }

        private VoxelWorld _world;
        private PlayerController _player;
        private GameObject _outline;
        private GameObject _highlight;
        private GameObject _crackOverlay;
        private bool _mining;
        private float _placeCooldown;
        private bool _padPlaceHeld;
        private Material _highlightMaterial;
        private Material _crackStageMaterial;
        private Texture2D[] _crackStages;
        private GameObject _heldBlock;
        private MeshFilter _heldFilter;
        private Mesh _heldMesh;
        private Material _heldMaterial;
        private int _heldSlot = -1;
        private byte _heldBlockId;
        private float _swing; // 0..1 place/mine swing animation
        private bool _swingOneShot;
        private bool _swingHeld;
        private int _crackStage = -1;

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
                color = new Color(1f, 1f, 1f, HighlightAlpha),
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
            _crackOverlay.transform.localScale = Vector3.one * 1.012f;
            _crackOverlay.SetActive(false);
            _outline.SetActive(false);
            BuildCrackStages(crackMaterial);
            BuildHeldBlock();
        }

        private void OnDestroy()
        {
            if (_highlightMaterial != null) Destroy(_highlightMaterial);
            if (_crackStageMaterial != null) Destroy(_crackStageMaterial);
            if (_heldMesh != null) Destroy(_heldMesh);
            if (_heldMaterial != null) Destroy(_heldMaterial);
            if (_crackStages != null)
                foreach (Texture2D tex in _crackStages)
                    if (tex != null) Destroy(tex);
        }

        /// <summary>
        /// Procedural crack textures (10 stages): dark branching
        /// lines that spread with mining progress, replacing the
        /// flat dark overlay that read as no feedback.
        /// </summary>
        private void BuildCrackStages(Material baseMaterial)
        {
            _crackStages = new Texture2D[10];
            var rng = new System.Random(20261213);
            // Fixed crack polylines from centre; stage reveals more.
            var lines = new System.Collections.Generic.List<(int, int)>[14];
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = new System.Collections.Generic.List<(int, int)>();
                double angle = rng.NextDouble() * System.Math.PI * 2;
                double x = 16, y = 16;
                for (int step = 0; step < 18; step++)
                {
                    lines[i].Add(((int)x, (int)y));
                    angle += (rng.NextDouble() - 0.5) * 0.9;
                    x += System.Math.Cos(angle) * 1.4;
                    y += System.Math.Sin(angle) * 1.4;
                    if (x < 1 || x > 30 || y < 1 || y > 30) break;
                }
            }
            for (int stage = 0; stage < 10; stage++)
            {
                var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                };
                var pixels = new Color32[32 * 32];
                int lineCount = 2 + stage * 12 / 9;
                float reveal = 0.25f + 0.75f * stage / 9f;
                for (int i = 0; i < lineCount && i < lines.Length; i++)
                {
                    var line = lines[i];
                    int steps = System.Math.Max(1,
                        (int)(line.Count * reveal));
                    for (int s = 0; s < steps; s++)
                    {
                        (int px, int py) = line[s];
                        for (int dy = 0; dy <= (stage > 6 ? 1 : 0); dy++)
                        for (int dx = 0; dx <= (stage > 6 ? 1 : 0); dx++)
                        {
                            int xx = px + dx, yy = py + dy;
                            if (xx >= 0 && xx < 32 && yy >= 0 && yy < 32)
                                pixels[yy * 32 + xx] =
                                    new Color32(10, 8, 6, 235);
                        }
                    }
                }
                tex.SetPixels32(pixels);
                tex.Apply();
                _crackStages[stage] = tex;
            }
            _crackStageMaterial = new Material(baseMaterial)
            {
                color = Color.white,
            };
            _crackStageMaterial.renderQueue = 3001;
            _crackOverlay.GetComponent<MeshRenderer>().sharedMaterial =
                _crackStageMaterial;
        }

        /// <summary>
        /// Held-block viewmodel with atlas textures + swing, so
        /// mining/placing has visible hand feedback (Godot parity
        /// issue #15, pulled into the fix round).
        /// </summary>
        private void BuildHeldBlock()
        {
            _heldBlock = new GameObject("HeldBlock");
            _heldBlock.transform.SetParent(_player.Eye.transform, false);
            _heldBlock.transform.localPosition =
                HeldBlockOffset(_player.Eye.aspect);
            _heldBlock.transform.localRotation =
                Quaternion.Euler(8f, -24f, 0f);
            _heldBlock.transform.localScale =
                Vector3.one * HeldBlockScale(_player.Eye.aspect);
            _heldFilter = _heldBlock.AddComponent<MeshFilter>();
            var renderer = _heldBlock.AddComponent<MeshRenderer>();
            Shader shader = Resources.Load<Shader>("GrayboxVertexColor");
            var material = new Material(shader) { name = "HeldBlock" };
            Texture2D atlas = Resources.Load<Texture2D>("atlas");
            if (atlas != null) material.mainTexture = atlas;
            // Transparent viewmodel (Wade 2026-12-15): same
            // blend setup as water, queue AFTER water (3000)
            // and highlight/crack (3001) so the held block
            // composites over them without sorting artifacts;
            // ZWrite off so its own faces don't self-occlude
            // the blend, depth test still on vs the world.
            material.SetFloat("_Alpha", HeldBlockAlpha);
            material.SetFloat("_SrcBlend",
                (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend",
                (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_CastShadow", 0f);
            material.renderQueue = 3002;
            _heldMaterial = material;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            RefreshHeldBlock();
        }

        private void RefreshHeldBlock()
        {
            byte id = SelectedBlock;
            if (_heldSlot == SelectedSlot && _heldBlockId == id &&
                _heldMesh != null) return;
            _heldSlot = SelectedSlot;
            _heldBlockId = id;
            if (_player != null) _player.SetAvatarHeldBlock(id);
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var cols = new System.Collections.Generic.List<Color>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            // Reuse the mesher on a lone block, then recentre.
            MeshData data = ChunkMesher.Build(
                (x, y, z) => x == 0 && y == 0 && z == 0 ? id : Blocks.Air,
                Vector2Int.zero);
            for (int i = 0; i < data.Vertices.Count; i++)
            {
                verts.Add(data.Vertices[i] - Vector3.one * 0.5f);
                norms.Add(data.Normals[i]);
                cols.Add(Color.white);
                uvs.Add(data.Uvs[i]);
            }
            tris.AddRange(data.OpaqueIndices);
            tris.AddRange(data.WaterIndices);
            if (_heldMesh != null) Destroy(_heldMesh);
            _heldMesh = new Mesh { name = "HeldBlock" };
            _heldMesh.SetVertices(verts);
            _heldMesh.SetNormals(norms);
            _heldMesh.SetColors(cols);
            _heldMesh.SetUVs(0, uvs);
            _heldMesh.SetTriangles(tris, 0);
            _heldMesh.RecalculateBounds();
            _heldFilter.sharedMesh = _heldMesh;
        }

        public void SetSelectedSlot(int slot)
        {
            SelectedSlot = Mathf.Clamp(slot, 0, Blocks.Hotbar.Length - 1);
            // Held block tracks selection immediately (Wade
            // 2026-12-14: held block visible at all times,
            // Minecraft-style), not next frame.
            if (_heldBlock != null) RefreshHeldBlock();
        }

        /// <summary>Assign a block to a hotbar slot (creative
        /// inventory). Persists per profile via settings;
        /// caller saves settings.</summary>
        public bool AssignHotbar(int slot, byte id)
        {
            if (slot < 0 || slot >= Blocks.HotbarSlots ||
                !Blocks.IsPlaceable(id)) return false;
            GameSettings settings = InputPoller.Settings;
            if (settings == null) return false;
            settings.Validate();
            settings.hotbarBlocks[slot] = id;
            _heldSlot = -1; // force held-block refresh
            RefreshHeldBlock();
            return true;
        }

        /// <summary>Pick-block: copy targeted block into the
        /// selected slot (Minecraft middle-click / PICK button).
        /// If it is already on the hotbar, select that slot.</summary>
        public bool PickBlock(byte id)
        {
            if (!Blocks.IsPlaceable(id)) return false;
            for (int i = 0; i < Blocks.HotbarSlots; i++)
                if (Blocks.HotbarBlock(InputPoller.Settings, i) == id)
                {
                    SetSelectedSlot(i);
                    return true;
                }
            return AssignHotbar(SelectedSlot, id);
        }

        // Harness diagnostics: held-block viewmodel state.
        public bool HeldBlockVisible =>
            _heldBlock != null && _heldBlock.activeSelf;
        public int HeldSlot => _heldSlot;
        public float HeldBlockMaterialAlpha =>
            _heldMaterial != null ? _heldMaterial.GetFloat("_Alpha")
                                  : -1f;
        public Vector3 HeldBlockLocalPosition =>
            _heldBlock != null ? _heldBlock.transform.localPosition
                               : Vector3.zero;

        /// <summary>Aspect-aware held-block offset (Loop 4
        /// round 2): the old fixed (0.60,-0.52) sat OFF-SCREEN
        /// in portrait (half-width at z=0.85, FOV 75, aspect
        /// 0.46 is ~0.30). Clamp inside the frustum at every
        /// aspect so the held block is always visible,
        /// lower-right, Minecraft-style.</summary>
        /// <summary>Held-block scale: constant screen-width
        /// fraction (~18%) at every aspect; fixed 0.30 was
        /// huge in portrait, tiny-feeling on desktop.</summary>
        public static float HeldBlockScale(float aspect)
        {
            float halfH = Mathf.Tan(75f * 0.5f * Mathf.Deg2Rad) * 0.85f;
            float halfW = halfH * Mathf.Max(0.2f, aspect);
            return Mathf.Clamp(halfW * 0.36f, 0.10f, 0.28f);
        }

        public static Vector3 HeldBlockOffset(float aspect)
        {
            const float z = 0.85f;
            float halfH = Mathf.Tan(75f * 0.5f * Mathf.Deg2Rad) * z;
            float halfW = halfH * Mathf.Max(0.2f, aspect);
            // Lower-right-of-centre: the far corner is crowded
            // by touch buttons/hotbar/name pill (screenshot
            // inspection 2026-12-14: corner placement hid the
            // block behind them in portrait).
            float x = Mathf.Min(0.42f, halfW * 0.30f);
            float y = -Mathf.Min(0.26f, halfH * 0.40f);
            // +z: camera looks along local +Z. The old -0.85
            // put the held block BEHIND the camera — it never
            // rendered (found by screenshot inspection,
            // Loop 4 round 2).
            return new Vector3(x, y, z);
        }

        private static GameObject BuildOutline(Material material)
        {
            var root = new GameObject("TargetOutline");
            const float t = 0.03f;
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
            if (_heldBlock != null)
                _heldBlock.SetActive(ControlEnabled &&
                    _player.CamMode ==
                        PlayerController.CameraMode.First);
            if (!ControlEnabled)
            {
                _outline.SetActive(false);
                _highlight.SetActive(false);
                _crackOverlay.SetActive(false);
                _mining = false;
                _dig.Reset();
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
            if (TouchState.HotbarTapCount != _hotbarTapSeen)
            {
                _hotbarTapSeen = TouchState.HotbarTapCount;
                if (TouchState.HotbarTapped >= 0)
                    SetSelectedSlot(TouchState.HotbarTapped);
            }

            CurrentHit = VoxelRaycast.Cast(_world.GetBlock,
                _player.LookOrigin, _player.LookDirection,
                PlayerController.Reach);
            // Pick-block: middle-click / pad / touch PICK button.
            if (InputPoller.Pressed("pick_block") &&
                CurrentHit.Hit)
                PickBlock(CurrentHit.Id);
            if (TouchState.PickPressCount != _pickPressSeen)
            {
                _pickPressSeen = TouchState.PickPressCount;
                if (CurrentHit.Hit) PickBlock(CurrentHit.Id);
            }
            // Touch mining targets the block under the finger.
            RayHit touchHit = default;
            bool touchTarget = TouchState.Mining || TouchState.Interacting;
            if (touchTarget)
                touchHit = CastFromScreen(TouchState.MineScreenPos);

            RayHit shownHit = touchTarget && touchHit.Hit ? touchHit : CurrentHit;
            bool hasTarget = shownHit.Hit && shownHit.Normal != Vector3Int.zero;
            string marking = InputPoller.Settings != null
                ? InputPoller.Settings.targetMarking : "auto";
            // Fix round 4 (Wade liked the old highlight look):
            // auto/highlight show BOTH the translucent fill
            // (alpha 0.16, tuned down from the whitening 0.28)
            // and the outline, with current targeting operation.
            // "outline" setting = outline only; "off" = neither.
            bool showFill = marking == "auto" || marking == "highlight";
            _outline.SetActive(hasTarget && marking != "off");
            _highlight.SetActive(hasTarget && showFill);
            if (hasTarget)
            {
                var pos = new Vector3(shownHit.Block.x, shownHit.Block.y,
                                      shownHit.Block.z) + Vector3.one * 0.5f;
                _outline.transform.position = pos;
                _highlight.transform.position = pos;
            }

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
            bool padPlacePressed = padPlace && !_padPlaceHeld;
            _padPlaceHeld = padPlace;

            bool mineHeld =
                (mouseActive && InputPoller.HeldByCategory(
                    "mine", InputPoller.SpecCategory.Mouse)) ||
                InputPoller.HeldByCategory(
                    "mine", InputPoller.SpecCategory.Key) ||
                TouchState.Mining || padMine;
            RayHit mineHit = TouchState.Mining ? touchHit : CurrentHit;
            bool mineHasTarget = mineHit.Hit &&
                                 mineHit.Normal != Vector3Int.zero &&
                                 WorldBorder.IsCellAllowed(
                                     mineHit.Block.x, mineHit.Block.z);
            // Intentional digging (Wade 2026-12-17 Option B):
            // DigSession digs ONE locked block over its short
            // dig time with crack progress + hit ticks; after
            // the break the hold is spent (no sweep) until
            // release. Touch locks the target so <=48px drift
            // keeps digging it; release or a deliberate >48px
            // drag (TouchControls ends Mining) cancels. If
            // the locked block changed under us, cancel
            // rather than break a stranger.
            if (_dig.Digging &&
                _world.GetBlock(_dig.Target.x, _dig.Target.y,
                                _dig.Target.z) != _dig.BlockId)
                _dig.Reset();
            DigSession.Event digEvent = _dig.Update(
                Time.deltaTime, mineHeld, mineHasTarget,
                mineHit.Block, mineHit.Id,
                lockTarget: TouchState.Mining);
            _mining = _dig.Digging;
            if (digEvent == DigSession.Event.Hit)
            {
                Vector3 hitPos = new Vector3(
                    _dig.Target.x, _dig.Target.y, _dig.Target.z) +
                    Vector3.one * 0.5f;
                OnMineHit?.Invoke(_dig.BlockId, hitPos);
            }
            else if (digEvent == DigSession.Event.Broke)
            {
                byte brokenId = _dig.BlockId;
                Vector3Int cell = _dig.Target;
                Vector3 brokenPos = new Vector3(
                    cell.x, cell.y, cell.z) + Vector3.one * 0.5f;
                _world.SetBlockAndRemesh(cell.x, cell.y, cell.z,
                                         Blocks.Air);
                OnEdit?.Invoke();
                OnBlockBroken?.Invoke(brokenId, brokenPos);
                BlocksBrokenCount++;
                LastBrokenId = brokenId;
            }
            int crackStage = CrackStageShown;
            _crackOverlay.SetActive(crackStage >= 0);
            if (_crackOverlay.activeSelf)
            {
                _crackOverlay.transform.position =
                    new Vector3(_dig.Target.x, _dig.Target.y,
                                _dig.Target.z) + Vector3.one * 0.5f;
                if (crackStage != _crackStage)
                {
                    _crackStage = crackStage;
                    _crackStageMaterial.mainTexture =
                        _crackStages[crackStage];
                }
            }
            else
                _crackStage = -1;
            RefreshHeldBlock();
            // Swing (Loop 5 polish): continuous chop while mining
            // (0.28s cycle, hit tick at the chop landing), one-shot
            // 0.22s swing on place. Alpha 0.60 preserved.
            if (_swingHeld)
            {
                // Harness pose hold; real input clears it below.
                if (_mining) _swingHeld = false;
            }
            else if (_mining)
            {
                float prev = _swing;
                _swing = Mathf.Repeat(_swing + Time.deltaTime / 0.28f, 1f);
                _swingOneShot = false;
            }
            else if (_swingOneShot)
            {
                _swing += Time.deltaTime / 0.22f;
                if (_swing >= 1f) { _swing = 0f; _swingOneShot = false; }
            }
            else
                _swing = Mathf.Max(0f, _swing - Time.deltaTime / 0.18f);
            if (_heldBlock != null)
            {
                float swingAngle = SwingAngle(_swing);
                float bob = _player.HorizontalSpeed > 0.5f &&
                            !_player.Flying
                    ? Mathf.Sin(Time.time * 9f) * 0.012f : 0f;
                _heldBlock.transform.localRotation =
                    Quaternion.Euler(8f + swingAngle, -24f,
                                     swingAngle * 0.18f);
                _heldBlock.transform.localScale = Vector3.one *
                    HeldBlockScale(_player.Eye.aspect);
                Vector3 heldBase = HeldBlockOffset(_player.Eye.aspect);
                _heldBlock.transform.localPosition = new Vector3(
                    heldBase.x,
                    heldBase.y - Mathf.Sin(_swing * Mathf.PI) * 0.09f
                    + bob,
                    heldBase.z - Mathf.Sin(_swing * Mathf.PI) * 0.05f);
            }
            // Highlight pulse while mining (impact feedback).
            if (_highlight.activeSelf)
            {
                float pulse = _mining
                    ? 1.002f + 0.006f *
                      (0.5f + 0.5f * Mathf.Sin(Time.time * 22f))
                    : 1.002f;
                _highlight.transform.localScale = Vector3.one * pulse;
            }

            // Placing: hold-repeat at Minecraft rate on
            // mouse/key/pad; touch tap places (buffered).
            bool placeHeld =
                (mouseActive && InputPoller.HeldByCategory(
                    "place", InputPoller.SpecCategory.Mouse)) ||
                InputPoller.HeldByCategory(
                    "place", InputPoller.SpecCategory.Key) ||
                padPlace;
            if (InputPoller.Pressed("place") || padPlacePressed)
                _placeCooldown = 0f;
            if (placeHeld && hasTarget && _placeCooldown <= 0f)
            {
                if (TryPlace(CurrentHit)) _placeCooldown = PlaceRepeat;
                else _placeCooldown = 0.05f; // retry soon, no spam
            }
            // Every tap places (Minecraft chain-tapping): consume
            // the full count delta, not one per frame.
            while (TouchState.PlaceTapCount != _placeTapSeen)
            {
                _placeTapSeen++;
                RayHit tapHit = CastFromScreen(TouchState.PlaceScreenPos);
                if (tapHit.Hit && tapHit.Normal != Vector3Int.zero)
                    TryPlace(tapHit);
            }
        }

        /// <summary>Harness: one place attempt at current target.</summary>
        public bool DebugTryPlace() =>
            CurrentHit.Hit && TryPlace(CurrentHit);

        private bool TryPlace(RayHit hit)
        {
            Vector3Int cell = hit.Block + hit.Normal;
            if (!WorldBorder.IsCellAllowed(cell.x, cell.z)) return false;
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
                BlocksPlacedCount++;
                OnBlockPlaced?.Invoke(SelectedBlock,
                    new Vector3(cell.x, cell.y, cell.z) +
                    Vector3.one * 0.5f);
                _swing = 0f; // place swing one-shot
                _swingOneShot = true;
                return true;
            }
            return false;
        }

    }
}
