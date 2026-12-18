using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

public sealed partial class ReportStageOne : MonoBehaviour
{
    [SerializeField] private Font interfaceFont;
    [SerializeField] private Material spriteMaterial;
    public const string CheckpointKey = "AnomalyReport.StageOne.ProductionChase";
    private enum Phase { Survey, Report, Verify, Blackout, Chase, Evacuate, Finished }

    private const float CrewPixelsPerUnit = 100f;
    private static readonly Color Ink = new Color32(13, 24, 33, 250);
    private static readonly Color Paper = new Color32(210, 230, 233, 255);
    private static readonly Color Signal = new Color32(136, 222, 226, 255);
    private static readonly Vector2Int[] Directions =
        { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
    private Vector2Int Entry => scenario == 1 ? new Vector2Int(8, 8) : new Vector2Int(7, 14);
    private Vector2Int EnemyEntry => scenario == 1 ? new Vector2Int(9, 14) : new Vector2Int(4, 13);

    private readonly List<Spot> spots = new List<Spot>();
    private readonly List<SpriteRenderer> crew = new List<SpriteRenderer>();
    private readonly HashSet<string> conversations = new HashSet<string>();
    private readonly HashSet<string> evidence = new HashSet<string>();
    private readonly Dictionary<string, Sprite> portraits = new Dictionary<string, Sprite>();
    private readonly Dictionary<Vector2Int, Vector2Int> parents = new Dictionary<Vector2Int, Vector2Int>();
    private readonly Queue<Vector2Int> frontier = new Queue<Vector2Int>();
    private Phase phase;
    private Action afterDialogue;
    private DialogueLine[] dialogue;
    private int line;
    private bool cutscene;
    private bool choosing;
    private Text notebookHint, heading, objective, hint, speaker, message, advance;
    private RectTransform hud, panel, choices, endPanel;
    private Image portrait, blackout, document;
    [SerializeField] private Tilemap ground;
    [SerializeField] private Tilemap walls;
    [SerializeField] private SpriteRenderer shutter;
    [SerializeField] private BoxCollider2D[] furniture;
    private readonly List<Bounds> furnitureBounds = new List<Bounds>();
    private AudioSource effects;
    [SerializeField] private SpriteRenderer scenePlayer, sceneEnemy;
    [SerializeField] private SpriteRenderer sceneD, sceneA, sceneT, sceneE, sceneC;
    private SpriteRenderer player, enemy;
    private Sprite[] playerFrames, enemyFrames, morphFrames;
    [SerializeField] private Camera view;
    private Spot nearest;
    private SpriteRenderer investigationMarker;
    private Vector2 enemySpawn, enemyTarget;
    private int playerDirection, enemyDirection;
    private float enemyGrace, lungeCooldown, lungeWindup, lungeRemaining;
    private bool locked;
    private Inventory inventory;
    private PlayerHealth health;
    private Item storageKey;
    private Talk menuChoices;
    private Text choiceOneLabel, choiceTwoLabel;
    private string room = "복도";
    private bool loungeOpened;
    private bool enemyCrossed;
    private float enemyDoorDelay;
    private Vector2Int ControlEntry => scenario == 1 ? new Vector2Int(30, 89) : new Vector2Int(7, 54);

    [Serializable]
    private sealed class Passage
    {
        public string label, scene;
        public Vector2Int point, destination;
    }

    [SerializeField] private int scenario;
    [SerializeField] private Tilemap obstacles;
    [SerializeField] private Vector2Int mapSpawn;
    [SerializeField] private Sprite pickupSprite;
    [SerializeField] private Passage[] passages;
    private static Vector2Int? arrival;
    private static readonly HashSet<string> power = new HashSet<string>();
    private static readonly HashSet<string> research = new HashSet<string>();
    private readonly List<(SpriteRenderer Actor, Sprite[][] Frames)> stalkers = new();
    private readonly float[] mutationTime = new float[4];
    private readonly int[] mutationDirection = new int[4];
    private RawImage vignette;
    private Texture2D[] flashlightMasks;
    private bool whiteoutRun, searching;
    private float snowTimer, snowDistance, snowGrace;
    private SpriteRenderer[] casualties;

    public static void ResetRun()
    {
        PlayerPrefs.DeleteKey(CheckpointKey);
        PlayerPrefs.Save();
        power.Clear();
        research.Clear();
        arrival = null;
    }

    private sealed class Spot
    {
        public Vector2 Position;
        public string Name;
        public Action Inspect;
        public Func<bool> Available;
        public bool IsInvestigation;
    }

    private void Start()
    {
        AudioListener.volume = PlayerPrefs.GetFloat("ReportVolume", 1);
        effects = gameObject.AddComponent<AudioSource>();
        if (furniture != null)
            foreach (BoxCollider2D obstacle in furniture)
                if (obstacle && obstacle.isActiveAndEnabled) furnitureBounds.Add(obstacle.bounds);
        BuildInterface();
        investigationMarker = RendererAt("조사 대상 표시", Arrow(), Vector2Int.zero, 8);
        investigationMarker.color = Signal;
        investigationMarker.enabled = false;
        playerFrames = ReportUI.Sheet("Film/Field", 3, 4, 100);
        enemyFrames = ReportUI.Sheet("Crew/E_Chase_96x96", 3, 4, 48);
        morphFrames = ReportUI.Sheet("Crew/morph", 4, 2, 60);
        LoadPortrait("R");
        player = scenePlayer ? scenePlayer : RendererAt("R", playerFrames[0], Entry, 5); player.sprite=playerFrames[0]; player.transform.localScale=Vector3.one;
        inventory = player.gameObject.AddComponent<Inventory>();
        health = player.gameObject.AddComponent<PlayerHealth>();
        menuChoices = gameObject.AddComponent<Talk>();
        menuChoices.onChoice1 = new UnityEvent();
        menuChoices.onChoice2 = new UnityEvent();
        enemy = sceneEnemy ? sceneEnemy : RendererAt("E 변이체", enemyFrames[0], EnemyEntry, 5);
        enemy.transform.localScale=Vector3.one; enemySpawn = scenario==1 && EnemyCell(new Vector2Int(8,11)) ? MainBuildingPlan.World(new Vector2Int(8,11)) : enemy.transform.position;
        enemy.enabled = false;
        if (scenario == 0) SetupInteractions();
        else
        {
            SetupPassages();
            if (scenario == 1) SetupMainStory();
            else if (scenario == 2) SetupPowerStory();
            else if (scenario == 3) SetupWhiteout();
            else SetupResearch();
        }

        Follow(1);

        if (scenario <= 1 && PlayerPrefs.HasKey(CheckpointKey))
        {
            if (scenario == 1 && PlayerPrefs.GetInt(CheckpointKey) == 2)
                ResumeAfterLockdown();
            else
                BeginChase();
            return;
        }

        if (arrival.HasValue || !scenePlayer)
            player.transform.position = MainBuildingPlan.World(scenario == 0
                ? new Vector2Int(19, 4) : arrival ?? mapSpawn);
        arrival = null;
        room = scenario == 1 ? "식당" : "복도";
        if(scenario==3){research.Add("최종 기록");BeginSnow();}
        if(scenario==2||scenario==4||scenario==3){
          PlayerPrefs.SetInt(CheckpointKey,scenario==2?3:scenario==4?4:5);
          PlayerPrefs.Save();
        }
        Follow(1);
        ShowObjective(player.transform.position);
        if (scenario == 1)
        {
            room = "식당";
            player.transform.position = MainBuildingPlan.World(new Vector2Int(8, 146));
            Follow(1);
            OpenLounge();
        }
        else if (scenario == 2 && !power.Contains("부품"))
            Speak(null, "D|야, 괜찮냐? 사람 놀라게 하기는.", "C|무리해서 일어나지 마.",
                "T|쓰러지기 전에 무슨 일이 있었는지 기억나십니까?",
                "R|…D? 너희 어제…", "A|R님, 괜찮아요? 얼굴이 너무 안 좋아요.", "R|…아니, 아무것도 아닙니다.", "R|(지금은 말하지 말자. 혼자 확인해야 한다.)", "R|(분명히 죽어 있었다. 네 사람 모두. E는 보이지 않는다.)",
                "C|발전기 상태가 좋지 않다. 구조선이 도착할 때까지 전력을 유지해야 해.",
                "R|제가 확인하겠습니다.");
    }

    private SpriteRenderer RendererAt(string name, Sprite sprite, Vector2Int cell, int order)
    {
        var item = new GameObject(name, typeof(SpriteRenderer));
        item.transform.SetParent(transform, false);
        item.transform.position = MainBuildingPlan.World(cell);
        var renderer = item.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = spriteMaterial;
        renderer.sortingOrder = order;
        return renderer;
    }

    public static void ContinueRun(){
        int state=PlayerPrefs.GetInt(CheckpointKey);
        arrival=null; power.Clear();research.Clear();
        if(state==5){research.Add("최종 기록");arrival=new Vector2Int(21,9);}
        SceneManager.LoadScene(state==3?"Stage2_PowerMap":state==4?"Stage3_ResearchMap":state==5?"ArcticOutdoorMap":"StageOne");
    }

    private void SetupInteractions()
    {
        AddRoom("침실 A", 6, 3, 2, 23);
        AddRoom("침실 B", 13, 3, 28, 23);
        AddRoom("휴게실", 21, 3, 54, 36);
        AddRoom("관제실", 32, 3, 2, 49);
        AddRoom("통신실", 38, 7, 28, 49);
        AddRoom("창고", 38, 13, 54, 49);
        AddRoom("침실 D", 8, 16, 2, 36);
        AddRoom("식당", 23, 16, 28, 36);
        AddRoom("침실 C", 32, 16, 54, 23);

        AddCrew("D", 56, 40, "늦었네 R. 오늘도 제일 마지막이야?", "아직 교대 전이라고? 그럼 커피 한 잔은 되겠다.");
        AddCrew("A", 62, 40, "아까 복도에서 이상한 소리가 들렸어.", "난방관이면 이렇게 일정한 간격으로 울릴 리가 없는데.");
        AddCrew("E", 59, 38, "음…… 아까도 들리긴 했어.", "어디 있었냐고? 그냥…… 여기저기.");
        AddCrew("T", 32, 40, "식사 기록은 다 남겨 뒀어.", "여섯 명 먹을 건 충분해. 나머지는 창고에서 확인하면 돼.");
        AddCrew("C", 11, 53, "설비 점검 자료부터 확인해. 사진만 보고 원인을 단정하지 말고.", "통신실 무전기를 써. 접속 기록도 남겨.");

        Inspect("침실 A 메모", 4, 27, "접힌 메모에 「점검 뒤에는 꼭 자물쇠를 확인할 것」이라고 적혀 있다.");
        Inspect("침실 B 사물함", 37, 27, "누군가 장갑 한 짝을 걸어 뒀다. 아직 축축하다.");
        Inspect("침실 C 침대", 56, 27, "이불을 급하게 털어 놓은 흔적. 아침에 일어난 뒤 손대지 않은 모양이다.");
        Inspect("침실 D 교대 기록", 4, 40, "어제와 같은 시간에 교대했다. 근무표엔 이상이 없다.");
        Inspect("식탁의 컵", 36, 40, "컵이 여섯 개 놓여 있다. 평소와 다를 것 없다.",
            documentArt: "enamel_mugs");
        Inspect("공동 사진", 59, 37, "우리 여섯이 휴게실에서 함께 찍은 사진이다.",
            documentArt: "team_photo_board");
        Inspect("복도 긁힌 자국", 24, 13, "바닥에 얕은 자국이 이어진다. 끝은 관제실 쪽이다.");
        Inspect("교신 수신 기록", 36, 52, "최근 무전은 들어온 순서대로 여기에 남는다.",
            "지원 요청을 보낸 뒤에도 수신 표시만 깜빡인다. 몇 문장은 잡음에 묻혔다.", true, "radio-transcript");
        Inspect("건물 상태 기록", 5, 52, "설비 점검 기록이 잠겨 있다. 이상 보고와 권한 확인 뒤에 열 수 있다.",
            "외부 출입 센서는 모두 닫힘이었다. 경보는 건물 내부에서 시작됐다.", true, "power_log_terminal");

        AddSpot("발전 설비 손상 사진", 8, 52, InspectDamagePhoto, () => phase <= Phase.Verify);
        AddSpot("본부 무전기", 31, 52, Radio, () => phase <= Phase.Verify);
        AddSpot("본관동 전체 봉쇄", 9, 52, () => OpenChoices("봉쇄 제어 장치",
            "비상 셔터를 내리고 외부 출입을 차단합니다.",
            "전체 봉쇄 실행", LockDown, "보류", null), () => phase == Phase.Chase);

        var keyRenderer = RendererAt("관제실 보조 출입 열쇠", ReportUI.Asset("Film/Key", 32),
            new Vector2Int(57, 52), 3);
        storageKey = keyRenderer.gameObject.AddComponent<Item>();
        storageKey.gameObject.SetActive(false);
    }

    private void SetupPassages()
    {
        foreach (Passage passage in passages)
        {
            bool external = !string.IsNullOrEmpty(passage.scene);
            string destination = passage.label.EndsWith(" 들어가기", StringComparison.Ordinal)
                ? passage.label.Substring(0, passage.label.Length - " 들어가기".Length) : "복도";
            Door door = external ? null : MakeDoor(passage.label, passage.destination);
            AddSpot(passage.label, passage.point.x, passage.point.y, () =>
            {
                if (external)
                {
                    if (scenario == 2 && !power.Contains("기록"))
                    {
                        Speak(null, "R|발전기를 재가동하고 내부 네트워크 기록을 확인해야 한다.");
                        return;
                    }
                    if (scenario == 4 && passage.scene == "Stage3_BasementMap" &&
                        (!research.Contains("기록001") || !research.Contains("CCTV") || !research.Contains("카드")))
                    {
                        Speak(null, "시스템|지하 출입 권한이 필요합니다. 기록, CCTV와 출입 카드를 확인하십시오.");
                        return;
                    }
                    if (scenario == 4 && passage.scene == "ArcticOutdoorMap" && !research.Contains("최종 기록"))
                    {
                        Speak(null, "R|아직 지하 기록을 확인하지 않았다.");
                        return;
                    }
                    if (scenario == 1)
                    {
                        StartCoroutine(CollapseOutside());
                        return;
                    }
                    arrival = passage.destination;
                    SceneManager.LoadScene(passage.scene);
                    return;
                }
                door.needKeys = scenario == 1 && destination == "관제실" && phase == Phase.Chase ? 1 : 0;
                if (!Travel(door, destination))
                    Speak(null, "시스템|관제실 출입 권한이 필요합니다.");
                else if (scenario == 1 && destination == "식당" && !loungeOpened)
                    OpenLounge();


            }, () => scenario == 1
                ? (external ? phase == Phase.Evacuate :
                    (phase != Phase.Chase || destination == "관제실"))
                : !whiteoutRun, isInvestigation: false);
        }
    }

    private void SetupMainStory()
    {
        AddCrew("D", 6, 145, "여섯 맞는데? 뭐가 잘못된 거 아니야?", "물자는 우리가 볼게.", sceneD);
        AddCrew("A", 12, 145, "명단을 다시 확인해 보는 게 좋지 않을까요?", "물자 목록은 제가 정리하고 있어요.", sceneA);
        AddCrew("T", 13, 145, "통신 기록에 누락된 부분이 있습니다.", "확인 중이에요.", sceneT);
        AddCrew("E", 132, 45, "R님, 저희는 이쪽으로 가면 되겠네요.", "무리하지 마세요. 같이 하면 금방 끝날 거예요.", sceneE);
        AddCrew("C", 30, 88, "분담한 구역부터 확인해.", "확인되면 알려 주겠다.", sceneC);
        AddSpot("생활 기록", 130, 45, () => InspectDuty("생활 기록",
            "R|지난번 기록까지 정리되어 있네요.", "E|늘 하던 일이잖아요. 문 두 번, 조금 쉬고 한 번. 그럼 제가 열어 드릴게요."), () => phase == Phase.Verify);
        AddSpot("인원 단말", 25, 189, () => InspectDuty("인원 단말",
            "시스템|등록 인원 5명   R · D · A · C · T", "R|어제 당직표엔 E가 내 옆에 서명했다. 여기엔 왜 없지?"), () => phase == Phase.Verify);
        AddSpot("전력 제어반", 88, 139, () => Speak(RevealE, "시스템|전력 제어반 부분 복구 완료.",
            "무전기|……치직……", "R|응답해 주세요. 무슨 일입니까?"), () => phase == Phase.Blackout);
        RendererAt("응급처치함", ReportUI.Asset("Film/Aid", 32), new Vector2Int(24, 8), 3);
        AddSpot("응급처치함", 24, 8, () =>
        {
            evidence.Add("응급처치");
            health.life = Mathf.Min(health.life + 1, 3);
            Speak(null, "R|응급처치 키트를 사용했다.");
        }, () => phase == Phase.Chase && health.life < 3 && !evidence.Contains("응급처치"));
        AddSpot("본관동 전체 봉쇄", 31, 88, () => OpenChoices("봉쇄 제어 장치",
            "비상 셔터를 내려 본관동 전체를 봉쇄한다.", "전체 봉쇄 실행", LockDown, "보류", null),
            () => phase == Phase.Chase);

        string[] members = { "D", "A", "C", "T" };
        Vector2Int[] positions = { new(8,8), new(14,8), new(21,8), new(27,8) };
        casualties = new SpriteRenderer[members.Length];
        for (int i = 0; i < members.Length; i++)
        {
            var body = RendererAt(members[i] + " 대원", crew[i < 2 ? i : i == 2 ? 4 : 2].sprite, positions[i], 4);
            body.transform.localRotation = Quaternion.Euler(0, 0, i%2==0?72+i*6:-109+i*9);
            body.color = new Color(.52f, .45f, .48f);
            Traces(i,body);body.enabled = false;
            casualties[i] = body;
        }
    }

    private void InspectDuty(string record, params string[] dialogueLines)
    {
        evidence.Add(record);
        Speak(() =>
        {
            if (!evidence.Contains("인원 단말") || !evidence.Contains("생활 기록")) return;
            phase = Phase.Blackout;
            PlayEffect("scrape");
            Speak(null, "시스템|전력 제어반 이상. 통신 구역의 제어반을 확인하십시오.",
                "R|제가 확인하고 오겠습니다.");
        }, dialogueLines);
    }

    private IEnumerator CollapseOutside()
    {
        cutscene = true;
        blackout.color = Color.black;
        yield return new WaitForSeconds(1.25f);
        PlayerPrefs.DeleteKey(CheckpointKey);
        PlayerPrefs.Save();
        SceneManager.LoadScene("Stage2_PowerMap");
    }

    private void SetupWhiteout()
    {
        blackout.color = new Color(.58f, .67f, .75f, .19f);
        Vector2Int[] lights = { new(17,9), new(19,11), new(23,14), new(27,14), new(26,16),
            new(25,17), new(25,21), new(27,23), new(29,24) };
        var lamp = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0,
            Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(.5f,.5f), 32);
        foreach (Vector2Int cell in lights)
        {
            var light = RendererAt("야외 안내등", lamp, cell, 3);
            light.color = new Color32(251, 207, 129, 235);
            light.transform.localScale = Vector3.one * (.30f / lamp.bounds.size.x);
        }
        SetVignette(1, new Color32(153, 167, 184, 255));
    }

    private void SetVignette(float opacity, Color32 tint)
    {
        var hazeObject = ReportUI.Place(blackout.transform, "제한 시야", 0, 0, 1, 1);
        vignette = hazeObject.gameObject.AddComponent<RawImage>();
        var haze = vignette;
        haze.color = new Color(1, 1, 1, opacity);
        haze.raycastTarget = false;
        haze.texture = CreateSightMask(tint, Vector2.zero);
    }

    private static Texture2D CreateSightMask(Color32 tint, Vector2 facing)
    {
        bool directional = facing != Vector2.zero;
        int size = directional ? 128 : 64;
        float center = (size - 1) * .5f;
        var mask = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var offset = new Vector2((x - center) / center * 1.78f, (y - center) / center);
            float nearEdge = .46f;
            float farEdge = .77f;
            if (directional)
            {
                float alignment = Vector2.Dot(facing, offset.normalized);
                float forward = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.1f, 1f, alignment));
                farEdge = Mathf.Lerp(.24f, .78f, forward);
                nearEdge = farEdge * .35f;
            }

            float strength = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(nearEdge, farEdge, offset.magnitude));
            pixels[y * size + x] = new Color32(tint.r, tint.g, tint.b, (byte)(strength * 252));
        }
        mask.SetPixels32(pixels);
        mask.Apply(false, true);
        return mask;
    }

    private void SetupPowerStory()
    {
        SetVignette(.72f, new Color32(1, 6, 13, 255));
        flashlightMasks = new Texture2D[4];
        var torch = RendererAt("손전등", ReportUI.Asset("Film/Lamp", 32), new Vector2Int(145, 49), 3);
        var fuse = RendererAt("교체 부품", ReportUI.Asset("Film/Module", 32), new Vector2Int(144, 48), 3);
        Vector2Int[] locations = { new(68,98), new(143,48), new(145,50), new(73,49) };
        string[] codes = { "A", "D", "T", "C" };
        for (int i = 0; i < codes.Length; i++)
        {
            string code = codes[i];
            LoadPortrait(code);
            var frames = new[]
            {
                ReportUI.Sheet($"Crew/{code}/walk-128px", 3, 4, CrewPixelsPerUnit),
                ReportUI.Sheet($"Crew/{code}_Mutation_02_96x96", 3, 4, 64),
                ReportUI.Sheet($"Crew/{code}_Mutation_03_96x96", 3, 4, 64),
                ReportUI.Sheet("Crew/W_Grab_96x96", 3, 4, 56)
            };
            var actor = RendererAt(code, frames[0][0], locations[i], 5);
            stalkers.Add((actor, frames));
        }

        AddSpot("발전기", 74, 49, () =>
        {
            power.Add("점검");
            Speak(null, "R|교체 부품과 손전등이 필요하다. 정비실을 찾아보자.");
        }, () => !power.Contains("점검"));
        AddSpot("손전등", 145, 49, () =>
        {
            power.Add("손전등");
            torch.enabled = false;
            vignette.color = new Color(1, 1, 1, .52f);
            Speak(null, "R|손전등을 챙겼다. 바라보는 쪽을 비출 수 있다.");
        }, () => power.Contains("점검") && !power.Contains("손전등"));
        AddSpot("퓨즈와 교체 모듈", 144, 48, () =>
        {
            power.Add("부품");
            fuse.enabled = false;
            Vector3 rear = player.transform.position + Vector3.right * 1.25f;
            PlaceNear(stalkers[0].Actor, rear);
            PlayEffect("scrape");
            Speak(null, "R|퓨즈를 챙겼다. 누가 내 바로 뒤에 서 있다.", "A|R님? 아, 죄송해요. 놀라셨어요?", "R|괜찮습니다.", "R|발소리가 들리지 않았다.");
        }, () => power.Contains("점검") && !power.Contains("부품"));
        AddSpot("감시실 CCTV", 70, 99, () =>
        {
            power.Add("감시");
            vignette.color = new Color(1, 1, 1, .97f);
            PlayEffect("shutter");
            Speak(()=>StartCoroutine(Shock(true)), "CCTV 01|정비실 — A", "CCTV 02|배전실 — A",
                "CCTV 03|본관동 복도. 봉쇄한 문 안쪽에 E가 서 있다.","CCTV 03|…없다. 다시 보니 복도는 비어 있다.",
                  "CCTV 04|감시실 문 앞에 한 사람이 서 있다.","CCTV 04|다시 채널을 돌리자 네 사람이 문을 에워쌌다.");
        }, () => power.Contains("부품") && power.Contains("손전등") && !power.Contains("감시"));
        AddSpot("비상 배전반", 2, 98, () =>
        {
            power.Add("배전");
            Speak(null, "시스템|비상 전력 연결.", "R|시선을 돌린 사이에… 모습이 달라졌다.");
        }, () => power.Contains("감시") && !power.Contains("배전"));
        AddSpot("발전기 부품 장착", 74, 49, () =>
        {
            power.Add("발전기");
            Speak(null, "시스템|교체 부품 장착 완료. 제어실에서 주 발전기를 재가동하십시오.");
        }, () => power.Contains("배전") && !power.Contains("발전기"));
        AddSpot("전력 제어 단말", 74, 97, () =>
        {
            power.Add("복구");
            vignette.color = new Color(1, 1, 1, .86f);
            PlayEffect("shutter");
            Speak(null, "시스템|주 발전기 재가동 완료. 내부 네트워크 연결 완료.",
                "본부|전력 공급 정상화를 확인했습니다. 구조선 도착까지 현재 상태를 유지하십시오.");
        }, () => power.Contains("발전기") && !power.Contains("복구"));
        AddSpot("연구동 출입 기록", 72, 99, () =>
        {
            power.Add("기록");
            Speak(null, "출입 기록|R — 연구동 출입 확인.", "R|연구동에 들어간 기억은 없다.",
                "R|직접 확인해 봐야겠다.", "시스템|연구동으로 이동하십시오.");
        }, () => power.Contains("복구"));
    }

    private Vector2 FacingDirection() => playerDirection switch
    {
        0 => Vector2.down, 1 => Vector2.up, 2 => Vector2.left, _ => Vector2.right
    };

    private void UpdateStalkers(Vector2 position)
    {
        if (!power.Contains("배전")) return;
        Vector2 facing = FacingDirection();
        for (int i = 0; i < stalkers.Count; i++)
        {
            if (i > 0 && !power.Contains("발전기")) continue;
            if (i == 3 && !power.Contains("복구")) continue;
            var (actor, frames) = stalkers[i];
            Vector2 from = actor.transform.position;
            var delta = from - position;
            if (delta.sqrMagnitude > 225) continue;
            if (delta.sqrMagnitude < 36 && Vector2.Dot(facing, delta.normalized) >= .79f
                && ClearPath(position, from, true)) continue;
            var before=mutationTime[i];mutationTime[i] += Time.deltaTime;
            if(before<7 && mutationTime[i]>=7)PlayEffect("Film/Hiss");
            int phaseIndex = mutationTime[i] < 3 ? 0 : mutationTime[i] < 7 ? 1 : mutationTime[i] < 12 ? 2 : 3;
            var target = MainBuildingPlan.World(NextCell(MainBuildingPlan.Cell(from), ClosestEnemyCell(position)));
            var next = Vector2.MoveTowards(from, target, (1.6f + phaseIndex * .72f) * Time.deltaTime);
            next = Slide(actor, from, next - from);
            actor.transform.position = next;
            Animate(actor, frames[phaseIndex], next - from, ref mutationDirection[i]);
            if ((next - position).sqrMagnitude > .38f || !ClearPath(next, position, true)) continue;
            health.safeTime=2.2f; if(!health.TryTakeHit())return; if(health.life>0){StartCoroutine(FlashDamage());PlayEffect("scrape");return;} StartCoroutine(Scare("발전동에서 신호가 끊겼다.", frames[phaseIndex][0]));
            return;
        }
    }

    private void SetupResearch()
    {
        SetVignette(scenario == 5 ? .92f : .67f, new Color32(2, 6, 13, 255));
        if (scenario == 4)
        {
            AddSpot("기록 001", 133, 99, () =>
            {
                research.Add("기록001");
                PlayEffect("Film/Page");
                Speak(null, "기록 001|본부 등록 인원과 현장 확인 인원이 일치하지 않는다.",
                    "기록 001|현장 대원들은 추가 인원과 오랜 기간 함께 근무했다고 주장한다.");
            }, () => true);
            AddSpot("과거 CCTV", 70, 98, () =>
            {
                research.Add("CCTV");
                PlayEffect("scrape");
                Speak(()=>StartCoroutine(ArchiveBreak()), "CCTV|여섯 명이 연구동으로 들어간다. R, E, D, A, C, T.",
                      "R|촬영 날짜가… 우리가 도착하기 전이잖아.", "CCTV|지하 출입구 앞에 R과 E가 서 있다. R이 먼저 내려간다.","R|저기에 들어간 기억이 없어.");
            }, () => true);
            if (!research.Contains("카드") && pickupSprite)
                storageKey = RendererAt("지하 출입 카드키", ReportUI.Asset("Film/Pass",32), new Vector2Int(4, 47), 3)
                    .gameObject.AddComponent<Item>();
            return;
        }

        Inspect("격리실 A", 63, 47, "격리실 내부에 사람이 없다. 관찰 장비만 남아 있다.");
        Inspect("격리실 B", 79, 47, "문의 표시등은 켜져 있는데 안쪽은 텅 비었다.");
        AddSpot("기록 002", 62, 47, () =>
        {
            research.Add("기록002");
            PlayEffect("shutter");
            Speak(null, "R|이 기록은 어제 봤던 것과 날짜가 달라.", "기록 002|개체는 인간의 외형뿐 아니라 말투, 행동 습관, 기억까지 재현할 수 있는 것으로 추정된다.",
                "기록 002|대상자 본인 역시 정체를 인지하지 못할 가능성이 있다.");
        }, () => true);
        AddSpot("기록 003", 80, 47, () =>
        {
            research.Add("기록003");
            PlayEffect("scrape");
            Speak(null, "기록 003|신체 검사와 기억 검증에서 유의미한 차이를 발견하지 못했다.",
                "기록 003|현재로서는 누구도 인간이라고 확정할 수 없다.");
        }, () => research.Contains("기록002"));
        AddSpot("최종 식별 기록", 14, 99, () =>
        {
            research.Add("최종 기록");
            Speak(null, "R|기록도 기억도… 어느 쪽이 맞는 거지.", "최종 기록|R / E / D / A / C / T — 식별 불가.",
                "R|내가 인간이라는 증거가 있나?",
                "R|내가 기억하는 것들이 전부 내 기억이라는 증거는?",
                "본부|현장 탐사대, 응답 바랍니다. 구조선이 기지 인근에 도착했습니다. 지정된 구조 지점으로 이동하십시오.");
        }, () => research.Contains("기록003") && !research.Contains("최종 기록"));
    }

    private void BeginSnow()
    {
        whiteoutRun = true; playerDirection=1;player.sprite=playerFrames[3];
        snowTimer = 3f;
        Speak(null, "R|내가 움직일 때마다 반응하고 있다.", "R|움직이지 않으면 찾지 못하는 건가.",
            "시스템|촉수 소리가 들리면 멈추십시오. 소리가 사라지면 전진하십시오. 옆이나 뒤를 바라보지 마십시오.");
    }

    private void UpdateSnow(Vector2 move)
    {
        snowTimer -= Time.deltaTime;
        snowGrace -= Time.deltaTime;
        if(searching && (pulseDelay-=Time.deltaTime)<=0){PlayEffect("scrape");pulseDelay=.72f;}
        if (snowTimer <= 0)
        {
            searching = !searching; pulseDelay=0; if(!searching){effects.Stop();PlayEffect("Film/Ping");}
            snowTimer = searching ? UnityEngine.Random.Range(1.5f, 2.6f) : UnityEngine.Random.Range(2.5f, 4.7f);
            if (searching)
            {
                snowGrace = .48f;
                PlayEffect("Film/Hiss");
            }
        }
        heading.text = "야외  /  화이트아웃";
        hint.text = "↑ 또는 W   ·   구조 지점까지 전진";
        objective.text = searching ? "촉수 소리  ·  멈추세요" : "↑ 전진  ·  구조 지점으로";
        if (Mathf.Abs(move.x) > .1f || move.y < -.1f || (searching && snowGrace <= 0 && move.y > .1f))
        {
            StartCoroutine(Scare("설원에서 신호가 끊겼다.", ReportUI.Sheet("Crew/W_Grab_96x96", 3, 4, 64)[0]));
            return;
        }
        if (move.y <= .1f){Animate(player,playerFrames,Vector2.zero,ref playerDirection);return;}
        snowDistance += Time.deltaTime * 4;
        player.transform.position += Vector3.up * (Time.deltaTime * 1.05f);
        Footstep(Vector2.up*1.05f*Time.deltaTime);Animate(player, playerFrames, Vector2.up*1.05f*Time.deltaTime, ref playerDirection);
        Follow(1);
        if (snowDistance < 26f) return;
        cutscene = true;
        Speak(() => OpenChoices("R", "돌아가도 되는 걸까. 내가 그들과 같은 존재라면?",
            "구조선에 탑승", () => SceneManager.LoadScene("EndingA"),
            "기지에 남기", () => SceneManager.LoadScene("EndingB")),
            "본부|생존 대원, 응답 바랍니다. 구조 지점에 도착하셨습니까?",
            "R|…네.", "본부|확인했습니다. 구조선에 탑승하십시오.","R|무전을 끄려는데 장갑에 묻은 피가 눈에 들어왔다.","R|기지에서 본 그 기록이 맞다면, 내가 타는 순간 배 안에도 하나가 더 생긴다.");
    }

    private IEnumerator Scare(string description, Sprite art)
    {
        cutscene = true;
        PlayEffect("scrape");
        blackout.color = Color.black;
        FadeMusic(true);hud.gameObject.SetActive(false);yield return new WaitForSeconds(.22f);PlayEffect("Film/Hit");
        var flash = ReportUI.Image(blackout.transform, "Jumpscare", .27f, .14f, .73f, .86f, Color.white);
        flash.sprite = scenario==3?ReportUI.Asset("Film/Blind"):art; if(scenario==3){flash.rectTransform.anchorMin=Vector2.zero;flash.rectTransform.anchorMax=Vector2.one;PlayEffect("Film/Impact");}
        flash.preserveAspect = true;
        for(float t=0;t<.45f;t+=Time.deltaTime){
            flash.rectTransform.localScale=Vector3.one*(1+Mathf.Min(t*6f,1f)*(scenario==3?.28f:1.6f));
            flash.rectTransform.anchoredPosition=new Vector2(16*Mathf.Sin(97*t),-t*180);
            yield return null;
        }
        Destroy(flash.gameObject);yield return new WaitForSeconds(.32f);FadeMusic(false);
        End("신호 소실", description);
    }

    private void AddRoom(string name, int doorX, int doorY, int roomX, int roomY)
    {
        var hallway = new Vector2Int(doorX, doorY);
        var threshold = new Vector2Int(roomX + 5, roomY + 6);
        var landing = new Vector2Int(roomX + 5, roomY + 5);
        var outLanding = hallway + (doorY == 3 ? Vector2Int.up
            : doorY == 16 ? Vector2Int.down : Vector2Int.left);

        Door enter = MakeDoor("DoorIn_" + name, landing);
        Door leave = MakeDoor("DoorOut_" + name, outLanding);
        AddSpot(name + " 출입문", hallway.x, hallway.y, () =>
        {
            enter.needKeys = name == "관제실" && phase >= Phase.Verify ? 1 : 0;
            if (!Travel(enter, name))
            {
                Speak(null, "R|비상 잠금이 걸렸다. 창고에서 관제실 보조 열쇠를 찾아야 한다.");
                return;
            }
            if (name == "휴게실" && !loungeOpened) OpenLounge();
        }, () => phase != Phase.Chase || name == "관제실", isInvestigation: false);
        AddSpot("복도로 나가기", threshold.x, threshold.y, () => Travel(leave, "복도"),
            () => phase != Phase.Chase, isInvestigation: false);
    }

    private Door MakeDoor(string name, Vector2Int destination)
    {
        var item = new GameObject(name);
        item.transform.SetParent(transform, false);
        var target = new GameObject("착지점");
        target.transform.SetParent(item.transform, false);
        target.transform.position = MainBuildingPlan.World(destination);
        var door = item.AddComponent<Door>();
        door.target = target.transform;
        return door;
    }

    private bool Travel(Door door, string destination)
    {
        var previous = player.transform.position;
        if (!door.TryUse(player.transform)) return false;
        var landing=player.transform.position;
        player.transform.position=previous;
        if(!PlaceNear(player,landing)) return false;
        PlayEffect("Film/Ping");lastGoal=null;
        room = destination;
        Follow(1);
        ShowObjective(player.transform.position);
        if (phase == Phase.Chase)
        {
            enemyCrossed = false;
            enemyDoorDelay = 1.25f;
        }
        return true;
    }

    private void OpenLounge()
    {
        loungeOpened = true;
        if (scenario == 1)
        {
            Vector3 ePosition = crew[3].transform.position;
            Vector3 cPosition = crew[4].transform.position;
            crew[3].transform.position = MainBuildingPlan.World(new Vector2Int(7, 146));
            crew[4].transform.position = MainBuildingPlan.World(new Vector2Int(10, 147));
            Speak(() =>
            {
                crew[3].transform.position = ePosition;
                crew[4].transform.position = cPosition;
                phase = Phase.Verify;
            }, "본부|현장 탐사대, 응답 바랍니다. 현장 인원을 보고하십시오.",
                "C|전원 확인했다. 총 여섯 명이다.",
                "본부|다시 확인 바랍니다. 귀 탐사대는 다섯 명으로 편성되어 있습니다.",
                "D|여섯 맞는데? 뭐가 잘못된 거 아니야?",
                "A|명단을 다시 확인해 보는 게 좋지 않을까요?",
                "R|기록이 잘못된 건가. 아니면 내가 누락된 건가.",
                "C|R과 E는 생활 구역과 기록을 확인해. D와 A는 물자와 장비. T는 나와 통신을 점검한다.",
                "E|R님, 저희는 이쪽으로 가면 되겠네요.");
            return;
        }
        Speak(() => OpenChoices("C", "점검표부터 확인할까?",
                "점검표 확인", () => Speak(null, "C|관제실에 발전 설비 사진이 있어. 먼저 그걸 확인해."),
                "대원들과 대화", null),
            "D|늦었네 R. 오늘도 제일 마지막이야?",
            "R|아직 교대 시간 전이야.",
            "A|아까 복도에서 이상한 소리가 들렸어.",
            "D|난방관 소리겠지. 여기선 매일 나잖아.",
            "E|음…… 아까도 들리긴 했어.",
            "R|넌 어디 있었는데?",
            "E|그냥…… 여기저기.",
            "C|잡담은 나중에 하고 점검표부터 확인하자.");
    }

    private void InspectDamagePhoto()
    {
        if (!loungeOpened)
        {
            Speak(null, "R|설비 점검 사진이다. 교대 전에 대원들을 먼저 만나자.");
            ShowDocument("generator_damage_photo");
            return;
        }
        if (phase != Phase.Survey)
        {
            Speak(null, "R|외벽에 긁힌 자국이 길게 이어져 있다.");
            ShowDocument("generator_damage_photo");
            return;
        }
        phase = Phase.Report;
        Speak(() => OpenChoices("설비 점검 사진", "사진을 확인했다. 다음으로 무엇을 할까?",
                "사진 기록", () => Speak(null, "R|손상 위치를 남겼다. 통신실에서 본부에 보고하자."),
                "통신실 안내", () => Speak(null, "C|통신실은 복도 동쪽이다. 무전기로 지원을 요청해.")),
            "R|발전 설비 외벽이 긁혀 있다. 단순한 결빙 때문일까.",
            "C|사진만으론 원인을 단정하기 어려워. 통신실에서 본부에도 보고하자.");
        ShowDocument("generator_damage_photo");
    }

    private void LoadPortrait(string code)
    {
        var texture = Resources.Load<Texture2D>($"AnomalyReport/Crew/{code}/dialogue");
        texture.filterMode=FilterMode.Point; int topMargin = 0;
        var visible = new Rect(0, 0, texture.width, texture.height - topMargin);
        portraits.Add(code, Sprite.Create(texture, visible, new Vector2(.5f, .5f)));
    }

    private void AddCrew(string code, int x, int y, string first, string second, SpriteRenderer member = null)
    {
        LoadPortrait(code);
        if (!member)
        {
            var frame = ReportUI.Sheet("Crew/" + code + "/walk-128px", 3, 4, CrewPixelsPerUnit)[0];
            member = RendererAt(code, frame, new Vector2Int(x, y), 5);
        }
        member.transform.localScale=Vector3.one;member.sprite=ReportUI.Sheet("Crew/"+code+"/walk-128px",3,4,CrewPixelsPerUnit)[0];crew.Add(member);
        var talk = member.gameObject.AddComponent<Talk>();
        talk.lines = new[]
        {
            new DialogueLine { speaker = code, text = first },
            new DialogueLine { speaker = code, text = second }
        };
        AddSpot(code + " 대화", member.transform.position, () =>
        {
            bool firstTalk = conversations.Add(code);
            if (firstTalk && phase != Phase.Verify) Speak(null, talk.lines);
            else Speak(null, code + "|" + (phase == Phase.Verify ? code switch
            {
                "C" => "여기 있는 기록부터 대조해. 숫자가 어디서 달라졌는지 확인하자.",
                "T" => "화면에 뜬 것만 믿긴 어렵죠. 종이 기록부터 대조해 보세요.",
                "E" => "복도 쪽은 아직 안 봤어요? …같이 가 드릴까요.",
                "A" => "무전 끝나고도 잡음이 좀 오래 남았어요. 듣고 있었던 것처럼요.",
                _ => "사진은 분명 우리가 찍은 건데. 그날 뭐 했는지는 잘 안 떠오르네."
            } : second));
        }, () => phase <= Phase.Verify);
    }

    private void Inspect(string name, int x, int y, string first, string revised = null,
        bool verification = false, string documentArt = null)
    {
        AddSpot(name, x, y, () =>
        {
            if (phase == Phase.Verify && revised != null)
            {
                if (verification) evidence.Add(name);
                Speak(CheckEvidence, "R|" + revised);
                if (documentArt != null) ShowDocument(documentArt);
            }
            else
            {
                Speak(null, "R|" + first);
                if (documentArt != null) ShowDocument(documentArt);
            }
        }, () => phase <= Phase.Verify);
    }

    private void AddSpot(string name, int x, int y, Action action, Func<bool> available,
        bool isInvestigation = true)
    {
        AddSpot(name, MainBuildingPlan.World(new Vector2Int(x, y)), action, available, isInvestigation);
    }

    private void AddSpot(string name, Vector2 position, Action action, Func<bool> available,
        bool isInvestigation = false)
    {
        spots.Add(new Spot
        {
            Position = position,
            Name = name,
            Inspect = action,
            Available = available,
            IsInvestigation = isInvestigation
        });
    }

    static Sprite arrowSprite;
    static Sprite Arrow(){
        if(arrowSprite)return arrowSprite;
        var tex=new Texture2D(13,9,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        for(int y=0;y<9;y++)for(int x=0;x<13;x++){
          int d=y-Mathf.Abs(x-6);
          tex.SetPixel(x,y,d<0||d>5?Color.clear:d<2?Color.black:Color.white);
        }
        tex.Apply();return arrowSprite=Sprite.Create(tex,new Rect(0,0,13,9),new Vector2(.5f,.5f),26);
    }

    private void Radio()
    {
        if (phase != Phase.Report)
        {
            Speak(null, phase == Phase.Verify ? "R|응답이 없다. 기지에 남은 기록을 대조해 보자."
                : "R|발전 설비 사진부터 확인해야 뭐라고 보고할 수 있겠다.");
            return;
        }
        phase = Phase.Verify;
        if (scenario == 1)
        {
            Speak(null, "본부|발전 설비 사진 수신했습니다. 현장 인원 다섯 명, 맞습니까?",
                "R|저를 포함하면 여섯 명입니다.",
                "본부|다시 확인했습니다. 공식 등록 인원은 다섯 명입니다.",
                "R|등록 명단을 읽어 주시겠습니까?",
                "무전기|……치직……",
                "R|본부? 응답 바랍니다. …기록실에 보관된 원본을 확인하자.");
            return;
        }
        if (storageKey) storageKey.gameObject.SetActive(true);
        Speak(null, "본부|기지 상태를 보고해 주십시오.",
            "R|발전 설비에 손상 흔적이 있습니다. 현장 확인이 필요합니다.",
            "본부|확인했습니다. 추가 자료를 전송해 주십시오.",
            "R|통신 상태가 좋지 않습니다. 반복해 주십시오.",
            "본부|……수신 상태 불안정……",
            "시스템|관제실 출입 잠금. 보조 열쇠로 접근할 수 있습니다.");
    }

    private void OpenChoices(string name, string text, string first, Action firstAction,
        string second, Action secondAction)
    {
        choosing = true; nextAt=Time.time+1.9f*PolarFilm.Pace;
        menuChoices.choice1 = first;
        menuChoices.choice2 = second;
        menuChoices.onChoice1.RemoveAllListeners();
        menuChoices.onChoice2.RemoveAllListeners();
        if (firstAction != null) menuChoices.onChoice1.AddListener(() => firstAction());
        if (secondAction != null) menuChoices.onChoice2.AddListener(() => secondAction());
        Present(name, text);
        choiceOneLabel.text = "1 " + menuChoices.choice1;
        choiceTwoLabel.text = "2 " + menuChoices.choice2;
        advance.text = "";
        choices.gameObject.SetActive(true);
        choices.GetComponentInChildren<Button>().Select();
    }

    private void Choose(bool first)
    {
        if (!choosing) return;
        choosing = false;
        choices.gameObject.SetActive(false);
        EventSystem.current.SetSelectedGameObject(null);
        panel.gameObject.SetActive(false);
        hint.gameObject.SetActive(true);notebookHint.enabled=true;
        (first ? menuChoices.onChoice1 : menuChoices.onChoice2).Invoke();
    }

    private void InspectRoster()
    {
        const string roster = "탐사대 등록 명부";
        if (evidence.Contains(roster))
        {
            Speak(null, "R|등록 명단은 R, C, A, T, D. E의 이름이 없다.");
            return;
        }

        void RecordRoster(params string[] lines)
        {
            evidence.Add(roster);
            Speak(CheckEvidence, lines);
        }

        Speak(() => OpenChoices(roster, "E의 이름이 없다. 누구에게 이 사실을 말할까?",
                "C에게 알리기", () => RecordRoster("R|C, 명부에 E가 없어.",
                    "C|…그 이름을 언제 처음 들었는지 기억나?"),
                "E에게 묻기", () => RecordRoster("R|E, 네 이름이 명부에 없어. 언제 합류했지?",
                    "E|음… 제가 나중에 왔나요? 계속 같이 있었던 것 같은데.")),
            "명부|탐사대 등록 인원 5명. R, C, A, T, D.",
            "R|출력된 날짜는 출발 전이다. 왜 E의 이름이 없지?");
    }

    private void CheckEvidence()
    {
        if (scenario == 1)
        {
            if (evidence.Count == 3)
            {
                phase = Phase.Blackout;
                Speak(null, "R|등록은 다섯 명. 출입 기록은 여섯 번.",
                    "R|…복도에 있던 소리가 멎었다.");
            }
            return;
        }
        if (evidence.Count != 2) return;
        Speak(() => StartCoroutine(TransformE()),
            "R|발전 설비가 긁히고 통신이 끊겼는데, 출입 기록에는 외부 문이 열린 적이 없다.",
            "D|E, 지금 뭘 보고 있는 거야?",
            "E|……응?",
            "D|아까부터 멍하니 서 있잖아.",
            "E|그냥…… 너희가 신기해서.",
            "A|뭐가 신기한데?",
            "E|다들…… 같은 걸 보고도 다르게 느끼잖아.",
            "C|E. 지금은 장난칠 때가 아니야.",
            "E|……장난은 아닌데.");
    }

    private void RevealE()
    {
        blackout.color = new Color(.04f, .02f, .04f, .65f);
        PlayEffect("scrape");
        Speak(() => StartCoroutine(TransformE()), "E|그거 고칠 거예요? 그러면 안 되는데...", "E|아…… 이러면 놀라겠구나.");
    }

    private IEnumerator TransformE()
    {
        cutscene = true;
        room = "복도";
        player.transform.position = MainBuildingPlan.World(Entry);
        Follow(1);
        blackout.color = Color.black;
        PlayEffect("scrape");
        yield return new WaitForSeconds(.55f);

        yield return StartCoroutine(Shock(false));
        enemy.transform.position = enemySpawn;
        enemy.enabled = true;
        blackout.color = new Color(.18f, 0, 0, .22f);
        foreach (Sprite frame in morphFrames)
        {
            enemy.sprite = frame;
            yield return new WaitForSeconds(.075f);
        }
        blackout.color = Color.black;
        foreach (SpriteRenderer member in crew) member.enabled = false;
        yield return new WaitForSeconds(.40f);
        enemy.sprite = enemyFrames[0];
        blackout.color = new Color(.15f, 0, 0, .22f);
        cutscene = false;
        if (scenario == 1) { BeginChase(); yield break; }
        Speak(BeginChase,
            "D|뒤로 물러나!",
            "R|여기서 나가야 해…… 아니, 관제실로 가야 해.");
    }

    private void BeginChase()
    {
        phase = Phase.Chase; PlayEffect("Film/Rush");PlayEffect("Film/Drive"); pulseDelay=.55f; enemy.sprite=enemyFrames[0];
        room = "복도";
        enemyCrossed = false;
        if (inventory.keys == 0) inventory.AddKey();
        PlayerPrefs.SetInt(CheckpointKey, 1);
        PlayerPrefs.Save();
        foreach (SpriteRenderer member in crew) member.enabled = false;
        player.transform.position = MainBuildingPlan.World(Entry);
        enemy.transform.position = enemySpawn;
        enemyTarget = enemy.transform.position;
        if (casualties != null)
            foreach (SpriteRenderer body in casualties){body.gameObject.SetActive(true);body.enabled = true;}
        enemy.enabled = true;
        enemyGrace = .48f;
        lungeCooldown = 1.7f;
        lungeWindup = lungeRemaining = 0;
        blackout.color = new Color(.18f, 0, 0, .19f);
        Follow(1);
    }

    private void LockDown()
    {
        Debug.Log("PHASE END "+scenario+" "+player.transform.position); phase = Phase.Finished;
        locked = true;
        if (shutter) shutter.enabled = true;
        PlayEffect("shutter");
        if (scenario == 1)
        {
            PlayerPrefs.SetInt(CheckpointKey, 2);
            PlayerPrefs.Save();
            enemy.enabled = false;
            StartCoroutine(RecoverAfterLockdown());
            return;
        }
        Speak(() =>
        {
            PlayerPrefs.DeleteKey(CheckpointKey);
            PlayerPrefs.Save();
            End("STAGE 01 종료", "본관동 전체 봉쇄 완료. R은 관제실에서 의식을 잃었다.");
        }, "시스템|비상 셔터 폐쇄. 본관동 전체 출입이 차단됐습니다.",
            "R|여섯이서 교대하던 곳인데… 갑자기 이렇게 조용할 수가 있나.");
    }

    private IEnumerator RecoverAfterLockdown()
    {
        blackout.color = new Color(.03f, .04f, .07f, .65f);
        yield return new WaitForSeconds(.65f);
        PlayEffect("scrape");
        yield return new WaitForSeconds(1.1f);
        PlayEffect("Film/Knock");yield return new WaitForSeconds(.26f);PlayEffect("Film/Knock");yield return new WaitForSeconds(.76f);PlayEffect("Film/Knock");
        Speak(() =>
        {
            PlayEffect("scrape");
            ResumeAfterLockdown();
        }, "R|…문을 두드리고 있다.", "R|우리끼리 정한 신호다. 두 번, 쉬고, 한 번.","E|R.","E|문 좀 열어 줘.","E|추워.");
    }

    private void ResumeAfterLockdown()
    {
        phase = Phase.Evacuate;
        room = "관제실";
        if (inventory.keys == 0) inventory.AddKey();
        if (shutter) shutter.enabled = true;
        foreach (SpriteRenderer member in crew) member.enabled = false;
        enemy.enabled = false;
        player.transform.position = MainBuildingPlan.World(ControlEntry);
        blackout.color = new Color(.12f, .17f, .26f, .20f);
        Follow(1);
    }

    private void End(string title, string description)
    {
        Debug.Log("PHASE END "+scenario+" "+player.transform.position); phase = Phase.Finished;
        blackout.color = Color.black;
        hud.gameObject.SetActive(false);
        endPanel.gameObject.SetActive(true);
        ReportUI.Label(endPanel, title, .15f, .54f, .85f, .72f, 70, Signal);
        ReportUI.Label(endPanel, description, .13f, .44f, .87f, .53f, 34, Paper);
        if (!locked) ReportUI.Button(endPanel, "다시 시작", .36f, .29f, .64f, .39f, Ink, Paper,
            () =>
            {
                if (scenario == 2) power.Clear();
                if (scenario == 3) arrival = new Vector2Int(21, 9);
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }).Select();
        var titleButton = ReportUI.Button(endPanel, "타이틀로", .36f, .17f, .64f, .26f, Ink, Paper,
            () => SceneManager.LoadScene("ReportTitle"));
        if (locked) titleButton.Select();
    }

    private void BuildInterface()
    {
        new GameObject("Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var root = new ReportUI(transform, interfaceFont).Root;
        blackout = ReportUI.Image(root, "Emergency light", 0, 0, 1, 1, Color.clear);
        hud = ReportUI.Place(root, "HUD", 0, 0, 1, 1);
        notebookHint=ReportUI.Label(hud,"TAB   현장 수첩",.026f,.023f,.19f,.081f,24,Paper,TextAnchor.MiddleLeft);
          var compass=ReportUI.Image(hud,"Next",.69f,.893f,.975f,.97f,Ink);
        guide=ReportUI.Label(compass.transform,"",.045f,0,.95f,1,27,Signal,TextAnchor.MiddleCenter);
        if(scenario==3)compass.gameObject.SetActive(false);
        var header = ReportUI.Image(hud, "Objective background", .025f, .833f, .48f, .971f, Ink);
        heading = ReportUI.Label(header.transform, "", .046f, .52f, .95f, .93f, 33, Signal, TextAnchor.MiddleLeft);
        objective = ReportUI.Label(header.transform, "", .046f, .11f, .95f, .51f, 25, Paper, TextAnchor.MiddleLeft);
        hint = ReportUI.Label(hud, "", .20f, .038f, .80f, .108f, 31, Paper);
        var shadow = hint.gameObject.AddComponent<Outline>();
        shadow.effectColor = Ink;
        shadow.effectDistance = new Vector2(2, -2);

        still=ReportUI.Image(root,"Evidence",0,0,1,1,Color.white);
        DisplayStill(-1);
        panel = ReportUI.Image(root, "Dialogue", .065f, .048f, .935f, .288f, Ink).rectTransform;
        var portraitFrame = ReportUI.Image(panel, "Portrait frame", .026f, .12f, .152f, .88f,
            new Color32(21, 38, 48, 255));
        portrait = ReportUI.Image(portraitFrame.transform, "Portrait", .065f, .03f, .935f, .96f, Color.white);
        portrait.preserveAspect = true;
        speaker = ReportUI.Label(panel, "", .174f, .68f, .91f, .93f, 36, Signal, TextAnchor.MiddleLeft);
        message = ReportUI.Label(panel, "", .174f, .30f, .951f, .67f, 34, Paper, TextAnchor.MiddleLeft);
        advance = ReportUI.Label(panel, "", .67f, .03f, .84f, .27f, 23, Paper, TextAnchor.MiddleRight);
        var next = ReportUI.Button(panel, "다음", .85f, .047f, .95f, .265f, new Color32(35, 65, 75, 255), Paper, NextLine);
        next.navigation = new Navigation { mode = Navigation.Mode.None };
        document = ReportUI.Image(panel, "Evidence preview", .67f, .31f, .96f, .94f, Color.white);
        document.enabled = false;
        choices = ReportUI.Place(panel, "Report options", 0, 0, 1, 1);
        ReportUI.Image(choices, "Options background", .18f, .03f, .96f, .29f, Ink);
        choiceOneLabel = ReportUI.Button(choices, "", .35f, .052f, .60f, .265f,
            new Color32(35, 65, 75, 255), Paper, () => Choose(true)).GetComponentInChildren<Text>();
        choiceTwoLabel = ReportUI.Button(choices, "", .64f, .052f, .89f, .265f,
            new Color32(35, 65, 75, 255), Paper, () => Choose(false)).GetComponentInChildren<Text>();
        choices.gameObject.SetActive(false);
        panel.gameObject.SetActive(false);
        endPanel = ReportUI.Place(root, "Result", 0, 0, 1, 1);
        endPanel.gameObject.SetActive(false);
    }

    private void Speak(Action completion, params string[] lines)
    {
        Speak(completion, Array.ConvertAll(lines, entry =>
        {
            int divider = entry.IndexOf('|');
            return new DialogueLine { speaker = entry.Substring(0, divider), text = entry.Substring(divider + 1) };
        }));
    }

    private void Speak(Action completion, DialogueLine[] lines)
    {
        dialogue = lines; nextAt=Time.time+1.65f*PolarFilm.Pace;
        afterDialogue = completion;
        line = 0;
        ShowLine();
    }

    private void ShowLine()
    {
        DialogueLine entry = dialogue[line];
        Present(entry.speaker, entry.text);
        advance.text = "E / Enter";
    }

    private void Present(string name, string text)
    {
        panel.gameObject.SetActive(true);
        document.enabled = false;
        message.rectTransform.anchorMax = new Vector2(.951f, .67f);
        hint.gameObject.SetActive(false);notebookHint.enabled=false;
        DisplayStill(name=="CCTV 01"?6:name=="CCTV 02"?7:name=="CCTV"?1:name=="E"&&(text.StartsWith("그거")||text.StartsWith("아……"))?4:-1);
        if(name=="CCTV 03"){if(text.StartsWith("…"))CameraStill("Vacant");else DisplayStill(7);}
          if(name=="CCTV 04"){if(text.StartsWith("다시"))CameraStill("Four");else DisplayStill(7);}
          if(name=="CCTV"&&text.Contains("지하"))CameraStill("Steps");
          if(name=="E"&&phase==Phase.Finished)CameraStill("Vacant");
        if(name.StartsWith("CCTV")||name=="본부")PlayEffect("Film/Radio");
        speaker.text = name;
        message.text = text;
        portrait.enabled = portraits.TryGetValue(name, out Sprite thumbnail);
        portrait.sprite = thumbnail; Evidence(name,text);
        if(name.StartsWith("기록") && name!="기록 001")PlayEffect("Film/Page"); else if(name=="시스템")PlayEffect("Film/Ping");
        portrait.transform.parent.gameObject.SetActive(portrait.enabled);
    }

    private void ShowDocument(string texture)
    {
        document.sprite = ReportUI.Asset("Main/" + texture);
        document.preserveAspect = true;
        document.enabled = true;
        message.rectTransform.anchorMax = new Vector2(.64f, .67f);
    }

    private void PlayEffect(string name)
    {
        var clip=Resources.Load<AudioClip>("AnomalyReport/"+name);
        if(!clip){Debug.LogError("Missing cue "+name);return;}
        if(PolarFilm.Demo)Debug.Log("SOUND "+PolarReplay.frame+" "+name);
        effects.PlayOneShot(clip,name=="Film/Step"?.9f:name=="Film/Impact"?.47f:.7f);
    }

    private void NextLine()
    {
        if (dialogue == null || choosing) return;
        if (++line < dialogue.Length)
        {
            ShowLine();
            return;
        }

        dialogue = null;
        DisplayStill(-1);
        panel.gameObject.SetActive(false);
        hint.gameObject.SetActive(true);notebookHint.enabled=true;
        var completion = afterDialogue;
        afterDialogue = null;
        completion?.Invoke();
    }

    private void Update()
    {
        if (!player||NotesOpen()||Paused()) return;
        var keys = Keyboard.current;
        var pad = Gamepad.current;
        bool interact = (keys != null && (keys.fKey.wasPressedThisFrame || keys.eKey.wasPressedThisFrame
            || keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame))
            || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        if(PolarFilm.Demo&&(choosing||dialogue!=null)){AdvanceDemo();return;}
        if (choosing)
        {
            if (keys != null && (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame)) Choose(true);
            else if (keys != null && (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame)) Choose(false);
            return;
        }
        if (dialogue != null)
        {
            if (interact) NextLine();
            return;
        }
        if (cutscene || phase == Phase.Finished) return;

        Vector2 move = pad != null ? pad.leftStick.ReadValue() : Vector2.zero;
        if (keys != null)
        {
            move.x += Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed);
            move.y += Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed);
        }
        Pilot(ref move,ref interact);
        if (whiteoutRun)
        {
            UpdateSnow(move);
            return;
        }
        var motion = Vector2.ClampMagnitude(move, 1) * (phase == Phase.Chase ? 5.65f : 5.25f)
            * Mathf.Min(Time.deltaTime, .035f);
        var position = (Vector2)player.transform.position;
        position = Slide(player, position, motion);
        motion=position-(Vector2)player.transform.position; Footstep(motion); player.transform.position = position;
        Vector2 facingMotion = scenario == 2 ? move : motion;
        Animate(player, playerFrames, motion, ref playerDirection, facingMotion);
        Follow(1 - Mathf.Exp(-9 * Time.deltaTime));

        if (storageKey && storageKey.gameObject.activeSelf
            && ((Vector2)storageKey.transform.position - position).sqrMagnitude < .45f
            && storageKey.Collect(inventory))
        {
            PlayEffect("Film/Ping"); if (scenario == 4) research.Add("카드");
            Speak(null, scenario == 4 ? "시스템|지하 출입 카드키 획득." : "R|관제실 보조 출입 열쇠를 찾았다.");
        }

        ShowObjective(position); if(scenario==2) heading.text+="   /   목숨 "+health.life;
        FindSpot(position);
        if (dialogue == null && interact && nearest != null) nearest.Inspect();
        if (phase == Phase.Chase && dialogue == null && !choosing) MoveEnemy(player.transform.position);
        if (scenario != 2) return;
        if (power.Contains("손전등"))
        {
            if (!flashlightMasks[playerDirection])
                flashlightMasks[playerDirection] = CreateSightMask(new Color32(1, 6, 13, 255), FacingDirection());
            vignette.texture = flashlightMasks[playerDirection];
        }
        if (dialogue == null && !choosing && !interact) UpdateStalkers(player.transform.position);
    }

    private static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

    private bool PlaceNear(SpriteRenderer actor, Vector2 target)
    {
        for (int i=0;i<=Directions.Length;i++)
        {
            var point=i==0?target:target+(Vector2)Directions[i-1];
            if (!Passable(actor,new Vector2(-999,-999),point)) continue;
            actor.transform.position=point;
            return true;
        }
        return false;
    }

    private Vector2 Slide(SpriteRenderer mover, Vector2 p, Vector2 offset)
    {
        int count = Mathf.Max(1, Mathf.CeilToInt(offset.magnitude / .05f));
        offset /= count;
        for (int i = 0; i < count; i++)
        {
            var x = p + Vector2.right * offset.x;
            if (offset.x != 0 && Passable(mover,p,x)) p = x;
            var y = p + Vector2.up * offset.y;
            if (offset.y != 0 && Passable(mover,p,y)) p = y;
        }
        return p;
    }

    private bool Passable(SpriteRenderer mover, Vector2 from, Vector2 next)
    {
        if (!Walkable(next,mover==player?.29f:.22f)) return false;
        bool Blocks(SpriteRenderer actor, float limit)
        {
            if (!actor || actor==mover || !actor.enabled || !actor.gameObject.activeInHierarchy) return false;
            Vector2 at=actor.transform.position;
            float d=(next-at).sqrMagnitude;
            return d<limit*limit && d<(from-at).sqrMagnitude;
        }
        if (Blocks(player,.57f) || Blocks(enemy,.57f)) return false;
        foreach (var other in stalkers) if (Blocks(other.Actor,.57f)) return false;
        return true;
    }

    private bool WalkableCell(Vector2Int cell)
    {
        var tile = new Vector3Int(cell.x, -cell.y, 0);
        return ground.HasTile(tile) && (!walls || !walls.HasTile(tile)) && (!obstacles || !obstacles.HasTile(tile));
    }

    private bool Walkable(Vector2 center, float radius)
    {
        foreach(var actor in crew)if(actor && actor.enabled && actor.gameObject.activeInHierarchy && ((Vector2)actor.transform.position-center).sqrMagnitude<.45f)return false;
        return !HitsFurniture(center, radius)
            && WalkableCell(MainBuildingPlan.Cell(center + new Vector2(-radius, -radius)))
            && WalkableCell(MainBuildingPlan.Cell(center + new Vector2(-radius, radius)))
            && WalkableCell(MainBuildingPlan.Cell(center + new Vector2(radius, -radius)))
            && WalkableCell(MainBuildingPlan.Cell(center + new Vector2(radius, radius)));
    }

    private bool HitsFurniture(Vector2 center, float radius)
    {
        foreach (Bounds box in furnitureBounds)
        {
            if (center.x + radius > box.min.x && center.x - radius < box.max.x
                && center.y + radius > box.min.y && center.y - radius < box.max.y) return true;
        }
        return false;
    }

    private bool EnemyCell(Vector2Int cell) => Walkable(MainBuildingPlan.World(cell), .19f);

    private void FindSpot(Vector2 position)
    {
        nearest = null;
        float best = 2.2f;
        foreach (Spot spot in spots)
        {
            bool available = spot.Available();
            float distance = (position - spot.Position).sqrMagnitude;
            if (available && distance < best && ClearPath(position, spot.Position))
            {
                nearest = spot;
                best = distance;
            }
        }

        hint.text = phase==Phase.Chase && nearest==null ? "" : nearest != null ? $"[E]  {nearest.Name}" : "WASD / 방향키 이동   ·   E 상호작용";
    }

    private void LateUpdate()
    {
        if (!investigationMarker) return;
        investigationMarker.enabled = false;
        if (!player || dialogue != null || choosing || cutscene || whiteoutRun || phase == Phase.Finished
            || logbook || (pauseMenu && pauseMenu.gameObject.activeSelf)) return;

        Vector2 position = player.transform.position;
        Vector2? target = null;
        float bestDistanceSquared = 10f;
        foreach (Spot spot in spots)
        {
            if (!spot.IsInvestigation) continue;

            float distanceSquared = (spot.Position - position).sqrMagnitude;
            if (distanceSquared >= bestDistanceSquared || !spot.Available() || !ClearPath(position, spot.Position))
                continue;

            bestDistanceSquared = distanceSquared;
            target = spot.Position;
        }

        if (storageKey && storageKey.gameObject.activeInHierarchy)
        {
            Vector2 keyPosition = storageKey.transform.position;
            if ((keyPosition - position).sqrMagnitude < bestDistanceSquared && ClearPath(position, keyPosition))
                target = keyPosition;
        }

        if (!target.HasValue) return;
        investigationMarker.transform.position = target.Value + Vector2.up * .88f;
        investigationMarker.enabled = true;
    }

    private bool ClearPath(Vector2 start, Vector2 destination, bool includeFurniture = false)
    {
        int samples = Mathf.CeilToInt(Vector2.Distance(start, destination) * 6);
        for (int i = 1; i < samples; i++)
        {
            Vector2 point = Vector2.Lerp(start, destination, i / (float)samples);
            if (!WalkableCell(MainBuildingPlan.Cell(point)) || (includeFurniture && HitsFurniture(point, 0)))
                return false;
        }
        return true;
    }

    private void ShowObjective(Vector2 position)
    {
        if (scenario >= 4)
        {
            heading.text = "연구동 " + (scenario == 4 ? "1F" : "B1") + "  /  " + room;
            objective.text = research.Contains("최종 기록") ? "지상으로 돌아가 구조 지점으로 이동"
                : scenario == 4 ? (Goal()=="B1로 내려가기"?"출입 권한 확보  /  B1으로 이동":"조사  "+Goal()+"   "+research.Count+"/3")
                : !research.Contains("기록002") ? "제한 연구 구역에서 기록 002 확인"
                : !research.Contains("기록003") ? "기록 003 확인" : "기록 보관실에서 최종 식별 기록 확인";
            return;
        }
        if (scenario >= 2)
        {
            heading.text = scenario == 2 ? "발전동 1F  /  " + room : "야외  /  화이트아웃";
            objective.text = scenario == 3 ? "구조 지점까지 전진"
                : !power.Contains("점검") ? "발전기 상태 확인"
                : !power.Contains("손전등") || !power.Contains("부품") ? "정비실에서 손전등과 교체 부품 찾기"
                : !power.Contains("감시") ? "제어실에서 CCTV 확인"
                : !power.Contains("배전") ? "배전실에서 비상 전력 연결"
                : !power.Contains("발전기") ? "발전기실에서 부품 장착"
                : !power.Contains("복구") ? "제어실에서 주 발전기 재가동"
                : !power.Contains("기록") ? "연구동 출입 기록 확인" : "발전동 출구로 이동";
            return;
        }
        heading.text = "본관동 1F  /  " + room;
        switch (phase)
        {
            case Phase.Evacuate:
                objective.color = Signal;
                objective.text = "관제실 북동쪽 비상 해치로 나가세요";
                break;
            case Phase.Survey:
                objective.text = loungeOpened ? "관제실에서 발전 설비 사진 확인" : scenario == 1 ? "본부 무전  /  현장 인원 보고" : "휴게실에서 동료들과 만나기";
                break;
            case Phase.Report:
                objective.text = "동쪽 통신실에서 본부에 보고";
                break;
            case Phase.Verify:
                objective.text = scenario == 1
                    ? $"휴게실 생활 기록 · 기록실 인원 단말  {((evidence.Contains("생활 기록")?1:0)+(evidence.Contains("인원 단말")?1:0))}/2"
                    : (inventory.keys == 0 ? "통신실 수신 기록 확인 · 창고에서 보조 열쇠 찾기"
                       : $"수신 기록과 관제실 상태 기록 확인  {evidence.Count}/2");
                break;
            case Phase.Blackout:
                objective.text = "통신실 전력 제어반 확인";
                break;
            case Phase.Chase:
                objective.color = new Color32(255, 160, 143, 255);
                objective.text = room == "관제실" ? "봉쇄 제어 장치에서 전체 봉쇄를 실행하세요"
                    : "북동쪽 관제실까지 도망치세요";
                objective.text += $"  ·  목숨 {health.life}";
                break;
        }
    }

    private float pulseDelay;
    private void MoveEnemy(Vector2 position)
    {
        float elapsed = Mathf.Min(Time.deltaTime, .035f);
        if (room == "관제실" && !enemyCrossed)
        {
            enemyDoorDelay -= elapsed;
            if (enemyDoorDelay > 0) return;
            enemyCrossed = true; PlayEffect("Film/Impact");
            if(!PlaceNear(enemy,MainBuildingPlan.World(scenario == 1 ? ControlEntry : ControlEntry + Vector2Int.up))){
                enemyCrossed=false; return;
            }
            enemyTarget = enemy.transform.position;
        }
        enemyGrace -= elapsed;
        if (enemyGrace > 0) return;
        var from = (Vector2)enemy.transform.position;
        float distance = Vector2.Distance(from, position);
        lungeCooldown -= elapsed;
        pulseDelay-=elapsed;
        if(pulseDelay<=0){
            float pressure=1f-Mathf.InverseLerp(1.2f,8f,distance);
            pulseDelay=Mathf.Lerp(.96f,.43f,pressure);
            PlayEffect("Film/Pulse");
            blackout.color=new Color(.24f,.005f,.02f,.065f+pressure*.19f);
        }

        if (lungeWindup > 0)
        {
            lungeWindup -= elapsed;
            if (lungeWindup > 0) return;
            lungeRemaining = .32f; PlayEffect("Film/Rush");
        }
        else if (lungeRemaining <= 0 && lungeCooldown <= 0 && distance > 1.15f && distance < 3.3f
            && ClearPath(from, position, true))
        {
            lungeWindup = .38f; PlayEffect("Film/Hiss");
            lungeCooldown = 3.5f;
            enemy.color = new Color32(255, 142, 134, 255);
            PlayEffect("scrape");
            return;
        }

        if ((enemyTarget - from).sqrMagnitude < .001f)
        {
            var current = MainBuildingPlan.Cell(from);
            enemyTarget = MainBuildingPlan.World(NextCell(current, ClosestEnemyCell(position)));
        }

        bool lunging = lungeRemaining > 0;
        lungeRemaining -= elapsed;
        float speed = lunging ? 8.3f : Mathf.Lerp(5.24f, 6.55f, Mathf.InverseLerp(2f, 9f, distance));
        var next = Vector2.MoveTowards(from, enemyTarget, speed * elapsed);
        next = Slide(enemy, from, next - from);
        if (next == from) enemyTarget=from;
        enemy.transform.position = next;
        enemy.color = lunging ? new Color32(255, 195, 183, 255) : Color.white;
        Animate(enemy, enemyFrames, next - from, ref enemyDirection);
        if ((position - next).sqrMagnitude < .58f && ClearPath(next, position, true) && health.TryTakeHit())
        {
            if (health.life == 0) StartCoroutine(Scare("E가 R을 따라잡았다.",enemyFrames[0]));
            else StartCoroutine(FlashDamage());
        }
    }

    private IEnumerator FlashDamage()
    {
        PlayEffect("Film/Hit");
        player.color = new Color32(255, 138, 128, 255);
        yield return new WaitForSeconds(.26f);
        player.color = Color.white;
    }

    private Vector2Int ClosestEnemyCell(Vector2 position)
    {
        var playerCell = MainBuildingPlan.Cell(position);
        if (EnemyCell(playerCell)) return playerCell;
        var best = playerCell;
        float distance = float.PositiveInfinity;
        foreach (Vector2Int step in Directions)
        {
            Vector2Int adjacent = playerCell + step;
            Vector2 center = MainBuildingPlan.World(adjacent);
            float candidate = (position - center).sqrMagnitude;
            if (candidate < distance && EnemyCell(adjacent) && ClearPath(center, position, true))
            {
                best = adjacent;
                distance = candidate;
            }
        }
        return best;
    }

    private Vector2Int NextCell(Vector2Int start, Vector2Int destination)
    {
        if (start == destination || !EnemyCell(destination)) return start;
        frontier.Clear();
        parents.Clear();
        frontier.Enqueue(start);
        parents.Add(start, start);
        while (frontier.Count > 0)
        {
            Vector2Int current = frontier.Dequeue();
            foreach (Vector2Int direction in Directions)
            {
                Vector2Int next = current + direction;
                if (parents.ContainsKey(next) || !EnemyCell(next)) continue;
                Vector2 midpoint = (MainBuildingPlan.World(next) + MainBuildingPlan.World(current)) * .5f;
                if (HitsFurniture(midpoint, .19f)) continue;
                parents[next] = current;
                if (next == destination)
                {
                    while (parents[next] != start) next = parents[next];
                    return next;
                }
                frontier.Enqueue(next);
            }
        }
        return start;
    }

    private void Animate(SpriteRenderer renderer, Sprite[] frames, Vector2 motion, ref int direction,
        Vector2? facingMotion = null)
    {
        bool moving = motion.sqrMagnitude > .000001f;
        Vector2 facing = facingMotion ?? motion;
        if (facing.sqrMagnitude > .000001f)
            direction = Mathf.Abs(facing.y) > Mathf.Abs(facing.x) ? (facing.y < 0 ? 0 : 1)
                : (facing.x < 0 ? 2 : 3);
        float length=motion.magnitude;
          if(length>.38f)length=4*Time.deltaTime;
          stride.TryGetValue(renderer,out float distance);
          distance=moving?(distance+length)%1.52f:0;
          stride[renderer]=distance;
          int beat=Mathf.FloorToInt(distance/.38f)%4; int frame=moving?(beat==1?1:beat==3?2:0):0;
        renderer.sprite = frames[direction * 3 + frame];
    }

    private void Follow(float fraction)
    {
        var position = player.transform.position;
        var target = new Vector3(position.x, position.y, -10);
        if(phase==Phase.Chase && enemy && enemy.enabled && (room!="관제실"||enemyCrossed)){
            var offset=Vector2.ClampMagnitude((Vector2)(enemy.transform.position-position)*.35f,2.25f);
            target+=new Vector3(offset.x,offset.y,0);
            if(lungeRemaining>0)target+=new Vector3(.1f*Mathf.Sin(Time.time*101),.075f*Mathf.Cos(Time.time*88),0);
        }
        view.transform.position = Vector3.Lerp(view.transform.position, target, fraction);
    }
}






