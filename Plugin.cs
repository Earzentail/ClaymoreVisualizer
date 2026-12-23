using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ClaymoreVisualizer
{
    [BepInPlugin("com.earzentail.claymorevisualizer", "Claymore Visualizer", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        private const string MineTypeName = "MineDirectional";
        private const string ColliderTypeName = "MineDirectionalColliders";

        // After the last scene finishes loading, wait this long before the (single) scan.
        private const float ScanDelaySeconds = 5f;
        private const float NotificationSeconds = 2f;

        private ConfigEntry<bool> _enabled;
        private ConfigEntry<KeyboardShortcut> _toggleKey;
        private ConfigEntry<Color> _zoneColor;
        private ConfigEntry<bool> _throughWalls;
        private ConfigEntry<bool> _debugLog;

        private Type _mineType;
        private Type _collidersType;
        private readonly HashSet<int> _drawn = new HashSet<int>();
        private Material _material;
        private Mesh _cubeMesh;
        private Color _appliedColor;
        private Coroutine _pendingScan;

        // Notification state
        private string _notifText;
        private bool _notifOn;
        private float _notifUntil;
        private GUIStyle _notifStyle;

        // Visuals are children of the mine's colliders, so they are destroyed together with the mine / raid scene.
        private readonly Dictionary<Component, List<GameObject>> _tracked = new Dictionary<Component, List<GameObject>>();

        private void Awake()
        {
            _enabled = Config.Bind("General", "Enabled", true, "Turns the whole mod on/off (also toggled by the hotkey).");
            _toggleKey = Config.Bind("General", "Toggle key", new KeyboardShortcut(KeyCode.F8), "Hotkey to turn the mod on/off.");
            _zoneColor = Config.Bind("Visuals", "Zone color", new Color(1f, 0f, 0f, 0.3f), "Color and transparency (alpha) of the boxes.");
            _throughWalls = Config.Bind("Visuals", "Show through walls", false, "If true, zones are visible even behind geometry.");
            _debugLog = Config.Bind("Advanced", "Debug log", false, "Log every mine and collider found to the BepInEx console.");

            _mineType = FindType(MineTypeName);
            _collidersType = FindType(ColliderTypeName);
            if (_mineType == null)
            {
                Logger.LogWarning("Could not find type " + MineTypeName + " yet. Will retry at scan time; candidates:");
                LogMineCandidates();
            }

            BuildResources();

            _enabled.SettingChanged += (s, e) => OnEnabledChanged();
            _zoneColor.SettingChanged += (s, e) => ApplyVisualSettings(false);
            _throughWalls.SettingChanged += (s, e) => ApplyVisualSettings(false);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Update()
        {
            if (_toggleKey.Value.IsDown())
            {
                _enabled.Value = !_enabled.Value; // raises SettingChanged -> OnEnabledChanged
                ShowNotification(_enabled.Value);
            }
        }

        // ---------- enable / disable ----------

        private void OnEnabledChanged()
        {
            if (_enabled.Value)
            {
                SetVisualsActive(true);
                RunScan(); // one-time scan so zones appear right away if we're already in a raid
            }
            else
            {
                CancelPendingScan();
                SetVisualsActive(false);
            }
        }

        private void SetVisualsActive(bool active)
        {
            foreach (var kv in _tracked)
                foreach (var go in kv.Value)
                    if (go != null) go.SetActive(active);
        }

        // ---------- scanning (once per raid load) ----------

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!_enabled.Value) return;

            // Debounce: restart the timer on every scene load, so one scan runs after the last one.
            CancelPendingScan();
            _pendingScan = StartCoroutine(DelayedScan());
        }

        private IEnumerator DelayedScan()
        {
            yield return new WaitForSecondsRealtime(ScanDelaySeconds);
            _pendingScan = null;
            if (_enabled.Value) RunScan();
        }

        private void CancelPendingScan()
        {
            if (_pendingScan != null)
            {
                StopCoroutine(_pendingScan);
                _pendingScan = null;
            }
        }

        private void RunScan()
        {
            ApplyVisualSettings(false);

            if (_mineType == null)
            {
                _mineType = FindType(MineTypeName);
                _collidersType = FindType(ColliderTypeName);
                if (_mineType == null)
                {
                    Logger.LogWarning("Mine type " + MineTypeName + " not found; nothing to draw.");
                    return;
                }
            }

            try { Scan(); }
            catch (Exception e) { Logger.LogError(e); }
        }

        private void Scan()
        {
            // Drop entries for mines that no longer exist (e.g. after a raid ended).
            var dead = new List<Component>();
            foreach (var key in _tracked.Keys)
                if (key == null) dead.Add(key);
            foreach (var key in dead) _tracked.Remove(key);

            var mines = new List<UnityEngine.Object>();
            mines.AddRange(FindObjectsOfType(_mineType));
            if (_collidersType != null) mines.AddRange(FindObjectsOfType(_collidersType));

            foreach (var obj in mines)
            {
                var mine = obj as Component;
                if (mine == null || _tracked.ContainsKey(mine)) continue;

                var visuals = new List<GameObject>();
                var colliders = mine.GetComponentsInChildren<Collider>(true);

                if (_debugLog.Value)
                    Logger.LogInfo($"Mine '{mine.name}' at {mine.transform.position}, colliders: {colliders.Length}");

                foreach (var col in colliders)
                {
                    if (_debugLog.Value)
                        Logger.LogInfo($"  - {col.GetType().Name} '{col.name}' trigger={col.isTrigger} enabled={col.enabled}");

                    if (!col.isTrigger) continue;
                    if (!_drawn.Add(col.GetInstanceID())) continue;

                    GameObject box = null;
                    if (col is BoxCollider bc)
                    {
                        box = MakeBox(col.transform, bc.center, bc.size);
                    }
                    else
                    {
                        // Fallback for sphere/capsule/mesh colliders: axis-aligned bounding box.
                        var b = col.bounds;
                        if (b.size.sqrMagnitude < 1e-6f) continue;
                        var ls = col.transform.lossyScale;
                        var local = new Vector3(
                            ls.x != 0 ? b.size.x / Mathf.Abs(ls.x) : b.size.x,
                            ls.y != 0 ? b.size.y / Mathf.Abs(ls.y) : b.size.y,
                            ls.z != 0 ? b.size.z / Mathf.Abs(ls.z) : b.size.z);
                        box = MakeBox(col.transform, col.transform.InverseTransformPoint(b.center), local);
                        box.transform.rotation = Quaternion.identity; // world-aligned
                    }
                    if (box != null) visuals.Add(box);
                }

                if (visuals.Count == 0 && colliders.Length == 0)
                    Logger.LogWarning($"Mine '{mine.name}' has no colliders to draw. Try 'Debug log'.");

                _tracked[mine] = visuals;
            }
        }

        // ---------- rendering ----------

        private void BuildResources()
        {
            // Take a private copy of Unity's cube mesh so we can bake vertex colors into it.
            var prim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cubeMesh = Instantiate(prim.GetComponent<MeshFilter>().sharedMesh);
            Destroy(prim);

            var shader = Shader.Find("Hidden/Internal-Colored");
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _material.SetInt("_Cull", (int)CullMode.Off);
            _material.SetInt("_ZWrite", 0);
            _material.renderQueue = 3500;

            ApplyVisualSettings(true);
        }

        private void ApplyVisualSettings(bool force)
        {
            var c = _zoneColor.Value;
            if (force || c != _appliedColor)
            {
                _appliedColor = c;
                var colors = new Color[_cubeMesh.vertexCount];
                for (int i = 0; i < colors.Length; i++) colors[i] = c;
                _cubeMesh.colors = colors;
                _material.color = c;
            }
            _material.SetInt("_ZTest", (int)(_throughWalls.Value ? CompareFunction.Always : CompareFunction.LessEqual));
        }

        private GameObject MakeBox(Transform parent, Vector3 localCenter, Vector3 localSize)
        {
            var go = new GameObject("ClaymoreZoneVisual");
            go.layer = 0;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localCenter;
            t.localRotation = Quaternion.identity;
            t.localScale = localSize; // Unity cube is 1x1x1, so size == scale

            go.AddComponent<MeshFilter>().sharedMesh = _cubeMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            go.SetActive(_enabled.Value);
            return go;
        }

        // ---------- on-screen notification ----------

        private void ShowNotification(bool on)
        {
            _notifOn = on;
            _notifText = "Claymore Visualizer " + (on ? "ON" : "OFF");
            _notifUntil = Time.realtimeSinceStartup + NotificationSeconds;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_notifText) || Time.realtimeSinceStartup > _notifUntil) return;

            if (_notifStyle == null)
            {
                _notifStyle = new GUIStyle(GUI.skin.label)
                {
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }
            _notifStyle.fontSize = Mathf.RoundToInt(Screen.height / 1080f * 26f);

            var rect = new Rect(0f, Screen.height * 0.12f, Screen.width, Screen.height * 0.05f);

            _notifStyle.normal.textColor = Color.black; // simple shadow for readability
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), _notifText, _notifStyle);

            _notifStyle.normal.textColor = _notifOn ? new Color(0.3f, 1f, 0.3f) : new Color(1f, 0.35f, 0.35f);
            GUI.Label(rect, _notifText, _notifStyle);
        }

        // ---------- type lookup ----------

        private void LogMineCandidates()
        {
            try
            {
                var asm = Assembly.Load("Assembly-CSharp");
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }

                foreach (var t in types)
                {
                    if (t == null || t.FullName == null) continue;
                    if (!typeof(Component).IsAssignableFrom(t)) continue;
                    if (t.FullName.IndexOf("mine", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    Logger.LogInfo("  Candidate: " + t.FullName);
                }
            }
            catch (Exception e)
            {
                Logger.LogError("Candidate search failed: " + e);
            }
        }

        private static Type FindType(string fullName)
        {
            try
            {
                // Forces Assembly-CSharp to load if it hasn't been yet.
                var direct = Type.GetType(fullName + ", Assembly-CSharp", false);
                if (direct != null) return direct;
            }
            catch { /* fall through to the scan below */ }

            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var t = asm.GetType(fullName, false);
                    if (t != null) return t;
                }
                catch { /* ignore dynamic/odd assemblies */ }
            }
            return null;
        }
    }
}
