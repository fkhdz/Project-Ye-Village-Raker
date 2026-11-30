using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Editor-only acceptance run. Teleport shortens travel; interactions use the live Game View,
// real triggers, button listeners and normal scene loads. Evidence goes outside Assets.
[InitializeOnLoad]
public static class Phase20Playtest
{
    const string Flag = "YeVillage.Phase20.Playtest";
    const string Out = "Logs/Phase20/";
    const string Report = Out + "Playtest.txt";
    static readonly Stack<IEnumerator> tasks = new Stack<IEnumerator>();
    static readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
    static readonly Dictionary<KeyCode,int> pressed = new Dictionary<KeyCode,int>();
    static int frame, errors, audioId;
    static EditorWindow view;
    static PropertyInfo sizeIndex;
    static int OriginalSize => SessionState.GetInt(Flag + ".size", 0);
    static int Zone => SceneManager.GetActiveScene().buildIndex;
    static PlayerController Kades => Object.FindFirstObjectByType<PlayerController>();
    static TrashInventory Bag => Kades.GetComponent<TrashInventory>();
    static ShopManager Shop => Object.FindFirstObjectByType<ShopManager>();
    static int Points => ScoreManager.instance.currentPoin;
    static double Now => EditorApplication.timeSinceStartup;
    static T[] All<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsSortMode.None);
    static void Log(string s) => File.AppendAllText(Report, s + Environment.NewLine);
    static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Pass(string message) => Log("PASS " + message);

    static Phase20Playtest() { EditorApplication.playModeStateChanged += OnMode; }

    [MenuItem("YeVillage/20 - Playtest Three Zones")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            throw new InvalidOperationException("Simpan scene dan keluar dari Play Mode terlebih dahulu.");
        Directory.CreateDirectory(Out);
        if (File.Exists(Out + "Result.txt")) File.Delete(Out + "Result.txt");
        File.WriteAllText(Report, "Phase 20 | " + DateTime.Now.ToString("s") + Environment.NewLine);
        if (SceneManager.GetActiveScene().path != "Assets/Scenes/MainMenu.unity") EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        SessionState.SetBool(Flag, true);
        EditorApplication.EnterPlaymode();
    }

    static void OnMode(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(Flag, false)) return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            frame = -1; errors = 0; tasks.Clear(); held.Clear();
            pressed.Clear();
            VillageEditorInput.Pressed = k => pressed.TryGetValue(k, out int f) && Time.frameCount == f;
            VillageEditorInput.Held = held.Contains;
            VillageEditorInput.Movement = a => a == "Horizontal" ? (held.Contains(KeyCode.D)?1:0)-(held.Contains(KeyCode.A)?1:0)
                : (held.Contains(KeyCode.W)?1:0)-(held.Contains(KeyCode.S)?1:0);
            view = EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));
            view.Focus();
            sizeIndex = view.GetType().GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            SessionState.SetInt(Flag + ".size", (int)sizeIndex.GetValue(view));
            Application.logMessageReceived += OnLog;
            tasks.Push(Route());
            EditorApplication.update += Tick;
        }
        if (change == PlayModeStateChange.ExitingPlayMode)
        {
            foreach (var key in held.ToArray()) Key(key, false);
            VillageEditorInput.Pressed = null; VillageEditorInput.Held = null; VillageEditorInput.Movement = null;
            if (view && sizeIndex != null) sizeIndex.SetValue(view, OriginalSize);
            Application.logMessageReceived -= OnLog;
            EditorApplication.update -= Tick;
            tasks.Clear(); SessionState.EraseBool(Flag);
        }
    }

    static void OnLog(string message, string stack, LogType type)
    {
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) { errors++; Log(type + ": " + message + "\n" + stack); }
        if (message.StartsWith("[TrashSpawner] Zona 3 ->")) Log(message);
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying || frame == Time.frameCount || tasks.Count == 0) return;
        frame = Time.frameCount;
        try
        {
            while (tasks.Count != 0)
            {
                var top = tasks.Peek();
                if (!top.MoveNext()) { tasks.Pop(); continue; }
                if (top.Current is IEnumerator child) { tasks.Push(child); continue; }
                return;
            }
            Need(errors == 0, "Console errors=" + errors);
            Log("SUCCEEDED | Console errors=0, exceptions=0");
            File.WriteAllText(Out + "Result.txt", "SUCCEEDED");
        }
        catch (Exception e) { Log("FAILED | " + e); File.WriteAllText(Out + "Result.txt", "FAILED: " + e.Message); }
        EditorApplication.update -= Tick;
        EditorApplication.ExitPlaymode();
    }

    static IEnumerator Wait(Func<bool> until, string description, double timeout = 15)
    {
        double end = Now + timeout;
        while (!until()) { Need(Now < end, "Timeout: " + description + " (scene " + Zone + ")"); yield return null; }
    }
    static IEnumerator Delay(double seconds) { double end = Now + seconds; do { yield return null; } while (Now < end); }
    static void Key(KeyCode key, bool down)
    {
        if (down) { held.Add(key); pressed[key] = Time.frameCount + 1; } else held.Remove(key);
    }
    static IEnumerator Tap(KeyCode key, bool shift = false)
    {
        if (shift) { Key(KeyCode.LeftShift, true); yield return null; }
        Key(key, true); yield return null; yield return null;
        Key(key, false); if (shift) Key(KeyCode.LeftShift, false);
        yield return null; yield return null;
    }
    static void Click(string name)
    {
        var go = GameObject.Find(name);
        Need(go && go.TryGetComponent<Button>(out _) && go.GetComponent<Button>().IsInteractable(), "Tombol tidak tersedia: " + name);
        go.GetComponent<Button>().onClick.Invoke();
    }
    static void Move(Vector3 pos)
    {
        var rb = Kades.GetComponent<Rigidbody>(); rb.linearVelocity = Vector3.zero;
        rb.position = pos; Kades.transform.position = pos; Physics.SyncTransforms();
    }
    static IEnumerator Interact(Vector3 pos) { Move(pos); yield return Delay(.25); yield return Tap(KeyCode.E); }
    static IEnumerator Arrive(int zone)
    {
        yield return Wait(() => Zone == zone && (zone == 0 || Kades != null), "load " + zone);
        yield return Delay(.5);
        Need(All<AudioManager>().Length == 1 && AudioManager.Instance.GetInstanceID() == audioId, "BGM duplikat/putus di " + zone);
        Need(Time.timeScale == 1, "Time scale saat masuk " + zone);
    }
    static IEnumerator Shot(string name)
    {
        yield return null; Canvas.ForceUpdateCanvases();
        string file = Path.GetFullPath(Out + name + ".png");
        if (File.Exists(file)) File.Delete(file);
        ScreenCapture.CaptureScreenshot(file);
        yield return Wait(() => File.Exists(file) && new FileInfo(file).Length > 1000, "screenshot " + name);
    }
    static void Layout(Transform t)
    {
        foreach (var text in t.GetComponentsInChildren<TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            Need(text.font && text.font.name.Contains("Alegreya"), "Font " + text.name);
            Need(!text.isTextTruncated && !text.isTextOverflowing, $"Teks terpotong: {text.name} ({text.text}, font={text.fontSize:F1}, rect={text.rectTransform.rect.size}, preferred={text.preferredWidth:F1}x{text.preferredHeight:F1})");
            var bounds = text.textBounds;
            foreach (var p in new[] { bounds.min, bounds.max })
            {
                var screen = RectTransformUtility.WorldToScreenPoint(null, text.transform.TransformPoint(p));
                Need(screen.x >= -2 && screen.x <= Screen.width+2 && screen.y >= -2 && screen.y <= Screen.height+2, "Teks keluar layar: " + text.name);
            }
        }
    }
    static IEnumerator Overview(string name, Vector3 eye, Vector3 target)
    {
        Camera camera = Camera.main;
        var orbit = camera.GetComponent<ThirdPersonCamera>(); bool active = orbit.enabled;
        var pos = camera.transform.position; var rot = camera.transform.rotation;
        orbit.enabled = false;
        camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target-eye));
        yield return Shot(name);
        camera.transform.SetPositionAndRotation(pos, rot); orbit.enabled = active;
    }
    static IEnumerator Dialog(string id)
    {
        yield return Wait(() => DialogueManager.Instance && DialogueManager.Instance.IsOpen, "dialog " + id);
        var lines = Resources.Load<DialogueSequence>("Dialogue/" + id).lines;
        yield return Delay(.3);
        for (int i=0; i<lines.Length; i++)
        {
            var text = GameObject.Find("DialogueText").GetComponent<TextMeshProUGUI>();
            Need(text.text == lines[i].text, id + " baris " + i);
            text.ForceMeshUpdate(); Need(text.preferredHeight <= text.rectTransform.rect.height + 1, "Dialog terlalu panjang: " + id + " #" + i);
            Layout(text.transform.parent);
            if (i == 0 || i == lines.Length-1) yield return Shot(id + "-" + i);
            yield return Tap(KeyCode.Space);
        }
        Need(!DialogueManager.Instance.IsOpen, id + " harus ditutup"); Pass(id + " — " + lines.Length + " baris, nama/teks dalam layar");
    }
    static IEnumerator HudSizes()
    {
        foreach (var size in new[] { (1920u, 1080u), (1280u, 720u) })
        {
            PlayModeWindow.SetCustomRenderingResolution(size.Item1, size.Item2, "HUD " + size.Item1 + "x" + size.Item2);
            yield return Delay(.35);
            Need(Screen.width == size.Item1 && Screen.height == size.Item2,
                "Game View bukan " + size.Item1 + "x" + size.Item2 + " (aktual " + Screen.width + "x" + Screen.height + ")");
            yield return HudLayout(size.Item1 + "x" + size.Item2);
            Pass("HUD TMP layout — " + size.Item1 + "x" + size.Item2);
        }

        sizeIndex.SetValue(view, OriginalSize);
        yield return Delay(.25);
    }

    static IEnumerator HudLayout(string suffix)
    {
        var canvasGo = GameObject.Find("UIManager_Canvas");
        Need(canvasGo != null && canvasGo.GetComponent<Canvas>().enabled, "UIManager_Canvas tidak aktif saat cek HUD " + suffix);
        Transform hud = canvasGo.transform.Find("HUD_Panel");
        Need(hud != null, "HUD_Panel tidak ditemukan");

        UIManager ui = Object.FindFirstObjectByType<UIManager>();
        Need(ui != null && ScoreManager.instance != null, "UIManager/ScoreManager tidak ada");

        int oldPoints = Points;
        string oldHint = ui.targetReachedHint;
        try
        {
            ScoreManager.instance.currentPoin = ui.targetPoin;
            ui.targetReachedHint = "Target Zona 2 Tercapai! Buka Gerbang Utara [E] (300 Poin)";
            yield return null;

            var hintField = typeof(UIManager).GetField("progressHintText", BindingFlags.Instance | BindingFlags.NonPublic);
            var hint = hintField != null ? hintField.GetValue(ui) as TextMeshProUGUI : null;
            Need(hint != null && hint.gameObject.activeInHierarchy && hint.text == ui.targetReachedHint,
                "Hint terpanjang tidak tampil di HUD " + suffix);

            Canvas.ForceUpdateCanvases();
            Layout(hud);
            CheckHudContainment((RectTransform)hud, suffix);
            yield return Shot("HUD-" + suffix);
        }
        finally
        {
            ScoreManager.instance.currentPoin = oldPoints;
            ui.targetReachedHint = oldHint;
        }

        yield return null;
    }

    static void CheckHudContainment(RectTransform hud, string suffix)
    {
        Vector3[] corners = new Vector3[4];
        hud.GetWorldCorners(corners);
        Vector2 min = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
        Vector2 max = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
        Rect hudRect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);

        var texts = hud.GetComponentsInChildren<TextMeshProUGUI>()
            .Where(t => t != null && t.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(t.text))
            .ToArray();

        var rendered = new List<(string name, Rect rect)>();
        foreach (var text in texts)
        {
            text.ForceMeshUpdate();
            Bounds bounds = text.textBounds;
            Vector2 bmin = RectTransformUtility.WorldToScreenPoint(null, text.transform.TransformPoint(bounds.min));
            Vector2 bmax = RectTransformUtility.WorldToScreenPoint(null, text.transform.TransformPoint(bounds.max));
            Rect glyphRect = Rect.MinMaxRect(bmin.x, bmin.y, bmax.x, bmax.y);

            Need(glyphRect.xMin >= hudRect.xMin - 1f && glyphRect.xMax <= hudRect.xMax + 1f
                && glyphRect.yMin >= hudRect.yMin - 1f && glyphRect.yMax <= hudRect.yMax + 1f,
                "Teks HUD keluar kartu " + suffix + ": " + text.name + " " + glyphRect + " vs " + hudRect);
            rendered.Add((text.name, glyphRect));
        }

        for (int i = 0; i < rendered.Count; i++)
        {
            for (int j = i + 1; j < rendered.Count; j++)
            {
                Rect intersection = Rect.MinMaxRect(
                    Mathf.Max(rendered[i].rect.xMin, rendered[j].rect.xMin),
                    Mathf.Max(rendered[i].rect.yMin, rendered[j].rect.yMin),
                    Mathf.Min(rendered[i].rect.xMax, rendered[j].rect.xMax),
                    Mathf.Min(rendered[i].rect.yMax, rendered[j].rect.yMax));
                Need(intersection.width <= 1f || intersection.height <= 1f,
                    "Teks HUD tumpang tindih " + suffix + ": " + rendered[i].name + " vs " + rendered[j].name);
            }
        }
    }

    static IEnumerator MenuSizes(bool pause)
    {
        if (pause) { yield return Tap(KeyCode.Escape); Need(PauseMenu.isPaused, "Esc pause"); }
        foreach (bool hd in new[] { false, true })
        {
            if (hd) PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "Full HD"); else sizeIndex.SetValue(view, 0);
            yield return Delay(.35);
            if (hd) Need(Screen.width == 1920 && Screen.height == 1080, "Game View bukan 1080p");
            var card = GameObject.Find(pause ? "PauseBox_OuterFrame" : "MainCard_OuterFrame");
            string suffix = Screen.width + "x" + Screen.height;
            yield return Shot((pause ? "Pause-" : "MainMenu-") + suffix); Layout(card.transform);
            if (!pause) { Click("TutorialButton"); var panel = Object.FindFirstObjectByType<MainMenu>().tutorialPanel; Layout(panel.transform); yield return Shot("Petunjuk-"+suffix); Click("CloseButton"); }
            Pass((pause ? "Pause" : "MainMenu + Petunjuk") + " — " + suffix);
        }
        sizeIndex.SetValue(view, 0); yield return Delay(.25);
        if (pause) { Click("ResumeButton"); Need(!PauseMenu.isPaused && Time.timeScale == 1, "Lanjutkan"); }
    }
    static IEnumerator ShopOpen()
    {
        yield return Interact(Shop.transform.position + Shop.transform.forward * .55f + Vector3.up * .12f);
        Need(Shop.IsShopOpen && Time.timeScale==0 && Cursor.visible, "Toko tidak terbuka");
        Need(!GameObject.Find("UIManager_Canvas").GetComponent<Canvas>().enabled, "HUD menutupi toko");
        int shopGuard = Points; yield return Tap(KeyCode.F9);
        Need(Points == shopGuard, "Shortcut demo bocor saat toko");
        Layout(Shop.shopUIPanel.transform);
        Need((GameObject.Find("Item_6") != null) == (Zone == 3), "Filter renovasi");
    }
    static IEnumerator ShopClose()
    {
        yield return Tap(KeyCode.Escape); Need(!Shop.IsShopOpen && !PauseMenu.isPaused && Time.timeScale == 1, "Esc tutup toko");
    }
    static IEnumerator Funds(int required)
    {
        while (Points < required) { int prior=Points; yield return Tap(KeyCode.F9); Need(Points==prior+500, "F9 +500"); }
    }
    static IEnumerator Through(string name, int dest)
    {
        var exit = GameObject.Find(name).GetComponent<ZoneExitMarker>();
        int prior = Points; yield return Interact(exit.transform.position + Vector3.down * 1.4f);
        yield return Arrive(dest); Need(Points == prior, "Portal gratis " + name);
        Need(Bag.maxCapacity >= 3 && Kades.moveSpeed >= 7.5f, "Upgrade hilang di " + name);
        Need(!DialogueManager.Instance.IsOpen, "Intro berulang di " + name); Pass(name + " → " + dest + " saldo " + Points);
    }
    static IEnumerator BuyGate(int dest, int cost)
    {
        var gate = Object.FindFirstObjectByType<ZoneGate>(); int prior = Points;
        yield return Interact(gate.transform.position + new Vector3(0,.1f,-1.15f));
        yield return Arrive(dest); Need(Points == prior-cost, "Harga gerbang " + dest); Pass("Gerbang " + cost + " → zona " + dest);
    }
    static IEnumerator Demo(bool withShift)
    {
        int count=All<TrashItem>().Length; yield return Tap(KeyCode.F8);
        Need(All<TrashItem>().Length >= count+3, "F8 gagal menyiapkan tiga sampah di Zona " + Zone);
        var p=Kades.transform.position; yield return Tap(KeyCode.F10);
        Need((Vector3.Distance(p,Kades.transform.position)>2) == (Zone==3), "F10 salah zona");
        if (withShift) { yield return Tap(KeyCode.F10,true); Need(!GameManager.instance || !GameManager.instance.IsVictory, "Victory di luar Zona 3"); }
        Pass("Shortcut F8/F10" + (withShift ? "/Shift+F10" : "") + " — zona " + Zone);
    }
    static IEnumerator Movement(string label)
    {
        var root=Kades.transform; var pos=root.position;
        var anim=root.GetComponentsInChildren<Animator>().First(a => a.runtimeAnimatorController);
        var bones=anim.GetComponentsInChildren<Transform>(); var left=bones.First(b=>b.name=="Foot.L"); var right=bones.First(b=>b.name=="Foot.R");
        var l = new Bounds(root.InverseTransformPoint(left.position),Vector3.zero); var r = new Bounds(root.InverseTransformPoint(right.position),Vector3.zero);
        Key(KeyCode.W,true); double end=Now+.95;
        while (Now<end) { l.Encapsulate(root.InverseTransformPoint(left.position)); r.Encapsulate(root.InverseTransformPoint(right.position)); yield return null; }
        Need(anim.GetBool("isWalking") && Vector3.Distance(pos,root.position)>.3f,"W / Walk " + label);
        Need(Mathf.Min(l.size.magnitude,r.size.magnitude) > .05f, "Satu kaki diam " + label);
        Need(Mathf.Min(l.size.magnitude,r.size.magnitude)/Mathf.Max(l.size.magnitude,r.size.magnitude)>.6f,"Langkah asimetris " + label);
        float yaw=root.eulerAngles.y; Key(KeyCode.W,false); Key(KeyCode.D,true); yield return Delay(.45);
        Need(Mathf.Abs(Mathf.DeltaAngle(yaw,root.eulerAngles.y))>15,"Belokan gagal: " + label);
        yield return Shot("Walk-"+label); Key(KeyCode.D,false); yield return Delay(.22);
        Need(!anim.GetBool("isWalking") && new Vector2(Kades.GetComponent<Rigidbody>().linearVelocity.x,Kades.GetComponent<Rigidbody>().linearVelocity.z).magnitude<.2f,"Idle " + label);
        Pass("Walk/turn/idle " + label + " feet=" + l.size.magnitude.ToString("F2") + "/" + r.size.magnitude.ToString("F2"));
    }
    static void Boundaries()
    {
        for (int i=-29;i<=29;i++) foreach (var dir in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right})
        {
            Vector3 start = dir*27 + (dir.x==0?Vector3.right:Vector3.forward)*i + Vector3.up;
            Need(Physics.SphereCastAll(start,.35f,dir,6,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider.name.StartsWith("Wall_")),"Perimeter berlubang " + start);
        }
        foreach (var bin in All<TrashBin>()) Need(bin.GetComponentsInChildren<Collider>().Any(c=>!c.isTrigger && c.enabled),"Tong tanpa permukaan solid");
        Pass("236 sapuan perimeter termasuk sisi barat TPS, belakang gerbang dan tiga badan tong");
    }
    static void North()
    {
        for (float x=-36;x<=36;x+=.5f)
            Need(Physics.SphereCastAll(new Vector3(x,1,48),.32f,Vector3.forward,4,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider.name=="SolidCollider"),"Pagar utara berlubang: x="+x);
        var pts=Object.FindFirstObjectByType<TrashSpawner>().zona2SpawnPoints;
        Need(pts.Length==32 && pts.All(p=>p),"Spawn 32");
        var grove=GameObject.Find("North_Grove_P20"); Need(grove && grove.transform.childCount==8,"Dekorasi utara");
        foreach (var point in pts)
        {
            var p=point.position;
            Need(!(p.z > -2.6f && p.z < 9.6f) && !(Mathf.Abs(p.x)<3.5f && p.z>-4 && p.z<11), "Titik di air/jembatan: " + point.name);
            Need(Physics.Raycast(p+Vector3.up*3,Vector3.down,6,1<<LayerMask.NameToLayer("Ground"),QueryTriggerInteraction.Ignore), "Titik tanpa tanah: " + point.name);
        }
        foreach (var t in All<TrashItem>().Where(t=>t.originZone==2))
        {
            var p=t.transform.position;
            Need(Physics.Raycast(p+Vector3.up*2,Vector3.down,out var hit,4,1<<LayerMask.NameToLayer("Ground"),QueryTriggerInteraction.Ignore) && Mathf.Abs(p.y-hit.point.y)<.45f,"Ground-snap " + t.name + " " + p);
        }
        Pass("Zona 2: 145 sapuan barrier dan pagar; 32 titik, posisi sampah aktif di tanah");
    }
    static IEnumerator Pick(TrashItem item)
    {
        int prior=Bag.carriedTrash.Count; var p=item.transform.position;
        yield return Interact(new Vector3(p.x,.12f+p.y,p.z));
        Need(Bag.carriedTrash.Count==prior+1,"Pickup asli di zona " + Zone + " " + p);
    }
    static IEnumerator Sort(bool correct)
    {
        var tag=Bag.carriedTrash[0]; var bin=All<TrashBin>().First(b=>(b.acceptedTrashTag==tag)==correct);
        int prior=Points; yield return Interact(bin.transform.position+bin.transform.forward*.85f+Vector3.up*.08f);
        Need(Points == (correct ? prior+10 : Mathf.Max(0,prior-5)),"Skor tong " + tag + " vs " + bin.acceptedTrashTag);
    }
    static IEnumerator Route()
    {
        yield return Delay(.5); Need(Zone==0,"MainMenu"); audioId=AudioManager.Instance.GetInstanceID();
        Need(AudioManager.Instance.bgmSource.clip && AudioManager.Instance.bgmSource.volume>0,"BGM MainMenu");
        yield return MenuSizes(false); Click("PlayButton"); yield return Arrive(1);
        yield return Wait(() => DialogueManager.Instance && DialogueManager.Instance.IsOpen, "dialog Opening");
        int dialogGuard = Points; yield return Tap(KeyCode.F9);
        Need(Points == dialogGuard, "Shortcut demo bocor saat dialog");
        yield return Dialog("Opening");
        Need(StoryProgress.tutorialPanelOpen && Cursor.visible,"Tutorial sesudah opening dan kursor bebas"); Layout(GameObject.Find("TutorialOverlay").transform); yield return Shot("Tutorial-Zona1");
        int tutorialGuard = Points; yield return Tap(KeyCode.F9);
        Need(Points == tutorialGuard, "Shortcut demo bocor saat tutorial");
        yield return Delay(.4); yield return Tap(KeyCode.Space); Need(StoryProgress.tutorialDone,"Tutorial selesai");
        yield return Movement("Z1"); Boundaries(); yield return MenuSizes(true);
        yield return HudSizes();
        GameObject.Find("Exit_To_Zona2").GetComponent<ZoneExitMarker>().TryExecuteExit(); yield return Delay(.2); Need(Zone==1,"Bypass sebelum gate 150");
        yield return Interact(Shop.transform.position+Shop.transform.forward*.55f+Vector3.up*.12f); yield return Dialog("Zona1");
        yield return Demo(true); yield return Pick(All<TrashItem>().First(t=>t.CompareTag("Organik"))); yield return Sort(true);
        yield return Pick(All<TrashItem>().First(t=>t.CompareTag("Anorganik"))); yield return Sort(false);
        yield return Funds(700); yield return ShopOpen(); yield return Shot("Shop-Z1"); Click("Item_0"); Click("Item_1");
        Need(Bag.maxCapacity==3 && Kades.moveSpeed==7.5f,"Kantong/Boots"); yield return ShopClose(); yield return Movement("Z1-Boots");
        yield return BuyGate(2,150); yield return Dialog("Zona2"); North(); yield return Demo(true);
        GameObject.Find("Exit_To_Zona3").GetComponent<ZoneExitMarker>().TryExecuteExit(); yield return Delay(.2); Need(Zone==2,"Bypass sebelum gate 300");
        yield return Overview("Sungai-keruh", new Vector3(16,10,-6), new Vector3(0,0,4));
        var water=Object.FindFirstObjectByType<Zona2WaterPurificationController>(); int cleaned=water.CleanedCount;
        var b3=All<TrashItem>().First(t=>t.originZone==2 && t.CompareTag("B3")); yield return Pick(b3);
        Need(Kades.isSlowed && water.CleanedCount > cleaned,"B3 slow / pemurnian saat pickup"); yield return Shot("HUD-B3");
        cleaned=water.CleanedCount; yield return Tap(KeyCode.F7); Need(water.CleanedCount==cleaned+3,"F7 air");
        while(water.CleanedCount<12) yield return Tap(KeyCode.F7); yield return Wait(()=>water.CurrentCleanliness>=.99f,"Air jernih");
        yield return Overview("Sungai-jernih", new Vector3(16,10,-6), new Vector3(0,0,4));
        yield return Funds(2500); yield return ShopOpen(); Click("Item_2"); Click("Item_3"); Click("Item_4"); Click("Item_5");
        Need(!Kades.isSlowed && Bag.hasThickGloves,"Sarung tangan menghapus B3"); yield return ShopClose();
        Move(new Vector3(0,.1f,27)); yield return Delay(.3);
        yield return Overview("Utara-Z2", new Vector3(0,19,18), new Vector3(0,0,45)); yield return Movement("Z2-Boots");
        yield return Through("Exit_Back_To_Zone1",1); yield return Through("Exit_To_Zona2",2); CheckUpgrades();
        yield return BuyGate(3,300); yield return Dialog("Zona3"); CheckUpgrades();
        var pile=GameObject.Find("TumpukanSampah"); var all=All<TrashItem>().Where(t=>t.originZone==3).ToArray();
        int fixedCount = pile.GetComponentsInChildren<TrashItem>().Length;
        int dynamicCount = all.Count(t=>!t.transform.IsChildOf(pile.transform));
        Need(fixedCount == 12 && dynamicCount >= 22,$"Kuota Hybrid 12+22, aktual {fixedCount}+{dynamicCount}");
        Need(all.Select(t=>t.tag).Distinct().Count()==3,"Sebaran Hybrid");
        CheckPlaza(); yield return Demo(false); yield return Movement("Z3-Boots");
        yield return Pick(all.First(t=>!t.transform.IsChildOf(pile.transform))); yield return Pick(pile.GetComponentInChildren<TrashItem>());
        yield return Through("Exit_Back_To_Zone2",2); CheckUpgrades(); yield return Through("Exit_To_Zona3",3); CheckUpgrades();
        Need(StoryProgress.zone2GateUnlocked && StoryProgress.zone3GateUnlocked && StoryProgress.zone3IntroDone,"Status gerbang hilang");
        var gm=GameManager.instance; Vector3 hall=gm.balaiDesaRusak.transform.position + Vector3.up*1.6f;
        yield return Overview("Plaza-sebelum", hall + new Vector3(9,7,-16), hall);
        yield return Funds(1500); yield return ShopOpen(); yield return Shot("Shop-Z3"); int prior=Points; Click("Item_6");
        yield return null;
        Need(gm.IsVictory && !gm.IsVictoryPanelVisible, "Panel victory muncul sebelum jeda sinematik");
        Need(UIManager.instance != null && UIManager.instance.IsToastVisible, "Toast renovasi tidak terlihat");
        Need(UIManager.instance.ToastMessage == "BALAI DESA BERHASIL DIRENOVASI!", "Teks toast renovasi salah");
        Need(GameObject.Find("UIManager_Canvas").GetComponent<Canvas>().enabled, "Kanvas HUD mati saat toast selebrasi");
        yield return Overview("Plaza-sesudah", hall + new Vector3(9,7,-16), hall);
        yield return Wait(()=>gm.victoryPanelUI && gm.victoryPanelUI.activeInHierarchy,"Victory");
        Need(gm.IsVictory && Points==prior-1500 && gm.balaiDesaMegah.activeSelf && !gm.balaiDesaRusak.activeSelf && !gm.trashSpawner.isSpawning,"Renovasi asli");
        Need(AudioManager.Instance.bgmSource.clip==AudioManager.Instance.bgmVictory && Time.timeScale==0 && Cursor.visible,"Victory fanfare/cursor");
        Layout(gm.victoryPanelUI.transform); yield return Shot("Victory"); Pass("Renovasi berbayar 1500, prefab/VFX, fanfare, victory");
        Click("RestartButton"); yield return Arrive(1); CheckReset();
        // Independent action matrix: each button in each zone, including a fresh victory shortcut.
        for(int zone=1; zone<=3; zone++)
        {
            foreach(bool restart in new[] {true,false})
            {
                SceneManager.LoadScene(zone); yield return Arrive(zone);
                if(DialogueManager.Instance.IsOpen) DialogueManager.Instance.Close();
                if(StoryProgress.tutorialPanelOpen) {yield return Delay(.4); yield return Tap(KeyCode.Space);}
                yield return Tap(KeyCode.Escape); Need(PauseMenu.isPaused && Time.timeScale==0,"Pause di " + zone);
                Click("ResumeButton"); Need(!PauseMenu.isPaused && Time.timeScale==1,"Resume di " + zone);
                yield return Tap(KeyCode.Escape); Click(restart?"RestartButton":"MenuButton"); yield return Arrive(restart?1:0);
                if(restart) CheckReset(); else Need(!GameSession.HasActiveSession && !StoryProgress.openingDone && Cursor.visible,"Menu reset");
            }
            Pass("Esc, Lanjutkan, Ulangi dan Menu Utama dari Zona " + zone);
        }
        SceneManager.LoadScene(3); yield return Arrive(3); DialogueManager.Instance.Close();
        yield return Tap(KeyCode.F10,true); yield return Wait(()=>GameManager.instance.victoryPanelUI,"Shift+F10 Victory");
        Click("MainMenuButton"); yield return Arrive(0); Need(AudioManager.Instance.bgmSource.clip == AudioManager.Instance.bgmGameplay,"BGM menu usai victory");
        Pass("Shift+F10 Zona 3, Victory → Menu Utama");
    }
    static void CheckUpgrades()
    {
        Need(Bag.maxCapacity==7 && Bag.hasThickGloves && Kades.moveSpeed==7.5f && Shop.gerobakVisual && Shop.gerobakVisual.activeInHierarchy
            && Shop.gerobakVisual.transform.IsChildOf(Kades.transform) && ScoreManager.instance.hasCompostMachine && ScoreManager.instance.hasPressMachine,"Persistensi upgrade zona " + Zone);
    }
    static void CheckReset() => Need(Points==0 && Bag.maxCapacity==1 && Bag.carriedTrash.Count==0 && !Bag.hasThickGloves && !ScoreManager.instance.hasCompostMachine && !ScoreManager.instance.hasPressMachine && !StoryProgress.zone2GateUnlocked && !StoryProgress.zone3GateUnlocked && DialogueManager.Instance.IsOpen,"Reset harus kembali ke Opening tanpa upgrade");
    static void CheckPlaza()
    {
        var root=GameObject.Find("Zona3_BalaiDesa").transform;
        var obstacles=root.GetComponentsInChildren<Collider>().Where(c=>!c.isTrigger && (c.name.IndexOf("bench",StringComparison.OrdinalIgnoreCase)>=0 || c.name.IndexOf("tree",StringComparison.OrdinalIgnoreCase)>=0 || c.name.IndexOf("fence",StringComparison.OrdinalIgnoreCase)>=0)).ToArray();
        var anchors=new[]{Shop.transform,Shop.mesinKomposVisual.transform,Shop.mesinPressVisual.transform,GameObject.Find("Exit_Back_To_Zone2").transform}.Concat(All<TrashBin>().Select(b=>b.transform));
        foreach(var a in anchors) Need(!obstacles.Any(c=>c.bounds.SqrDistance(a.position+Vector3.up*.5f)<.16f),"Objek berhimpit di plaza: " + a.name);
        Pass("Plaza, Tetua, mesin, bin dan portal; 12 tumpukan + 22 dinamis, tiga kategori");
    }
}
