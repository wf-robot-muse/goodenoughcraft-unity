using UnityEngine;
using UnityEngine.InputSystem;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Mine/place interaction with Godot/Minecraft timing: hold LMB,
    /// cracks (progress) advance over the block's bare-hand break
    /// time; release or target switch resets; 0.25s between held
    /// breaks. RMB places, 0.30s held repeat. Hotbar 1-0 + wheel.
    /// </summary>
    public sealed class BlockInteractor : MonoBehaviour
    {
        private const float BreakDelay = 0.25f;
        private const float PlaceRepeat = 0.30f;

        public int SelectedSlot { get; private set; }
        public byte SelectedBlock => Blocks.Hotbar[SelectedSlot];
        public float MineProgress { get; private set; }
        public RayHit CurrentHit { get; private set; }

        private VoxelWorld _world;
        private PlayerController _player;
        private GameObject _outline;
        private GameObject _crackOverlay;
        private Vector3Int _mineTarget;
        private bool _mining;
        private float _mineElapsed;
        private float _breakCooldown;
        private float _placeCooldown;

        public void Init(VoxelWorld world, PlayerController player,
                         Material lineMaterial, Material crackMaterial)
        {
            _world = world;
            _player = player;
            _outline = BuildOutline(lineMaterial);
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

        private static GameObject BuildOutline(Material material)
        {
            var root = new GameObject("TargetOutline");
            const float t = 0.02f; // edge thickness
            const float s = 1.004f;
            // 12 edges of a unit cube centred on the block.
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

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard == null || mouse == null) return;

            // Hotbar selection.
            Key[] digitKeys =
            {
                Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
                Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0,
            };
            for (int i = 0; i < digitKeys.Length; i++)
                if (keyboard[digitKeys[i]].wasPressedThisFrame) SelectedSlot = i;
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0.01f)
                SelectedSlot = (SelectedSlot + Blocks.Hotbar.Length - 1) % Blocks.Hotbar.Length;
            else if (scroll < -0.01f)
                SelectedSlot = (SelectedSlot + 1) % Blocks.Hotbar.Length;

            Transform eye = _player.Eye.transform;
            CurrentHit = VoxelRaycast.Cast(_world.GetBlock, eye.position,
                                           eye.forward, PlayerController.Reach);
            bool hasTarget = CurrentHit.Hit && CurrentHit.Normal != Vector3Int.zero;
            _outline.SetActive(hasTarget);
            if (hasTarget)
                _outline.transform.position =
                    new Vector3(CurrentHit.Block.x, CurrentHit.Block.y, CurrentHit.Block.z)
                    + Vector3.one * 0.5f;

            _breakCooldown -= Time.deltaTime;
            _placeCooldown -= Time.deltaTime;
            bool active = _player.PointerLocked && !_player.SuppressMineUntilRelease;

            // Mining.
            if (active && mouse.leftButton.isPressed && hasTarget &&
                CurrentHit.Block.y > 0 && _breakCooldown <= 0f) // y=0 bedrock
            {
                if (!_mining || _mineTarget != CurrentHit.Block)
                {
                    _mining = true;
                    _mineTarget = CurrentHit.Block;
                    _mineElapsed = 0f;
                }
                _mineElapsed += Time.deltaTime;
                float needed = Blocks.BreakSeconds(CurrentHit.Id);
                MineProgress = Mathf.Clamp01(_mineElapsed / needed);
                if (_mineElapsed >= needed)
                {
                    _world.SetBlockAndRemesh(CurrentHit.Block.x, CurrentHit.Block.y,
                                             CurrentHit.Block.z, Blocks.Air);
                    _mining = false;
                    MineProgress = 0f;
                    _breakCooldown = BreakDelay;
                }
            }
            else
            {
                _mining = false;
                MineProgress = 0f;
            }
            _crackOverlay.SetActive(_mining && MineProgress > 0f);
            if (_crackOverlay.activeSelf)
            {
                _crackOverlay.transform.position =
                    new Vector3(_mineTarget.x, _mineTarget.y, _mineTarget.z)
                    + Vector3.one * 0.5f;
                float s = 1.002f;
                _crackOverlay.transform.localScale = Vector3.one * s;
            }

            // Placing.
            if (active && mouse.rightButton.isPressed && hasTarget && _placeCooldown <= 0f)
            {
                Vector3Int cell = CurrentHit.Block + CurrentHit.Normal;
                byte existing = _world.GetBlock(cell.x, cell.y, cell.z);
                var cellBounds = new Bounds(
                    new Vector3(cell.x, cell.y, cell.z) + Vector3.one * 0.5f, Vector3.one);
                if ((existing == Blocks.Air || existing == Blocks.Water) &&
                    !cellBounds.Intersects(_player.PlayerBounds))
                {
                    _world.SetBlockAndRemesh(cell.x, cell.y, cell.z, SelectedBlock);
                    _placeCooldown = PlaceRepeat;
                }
            }
        }
    }
}
