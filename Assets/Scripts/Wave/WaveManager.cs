using System;
using System.Collections.Generic;
using UnityEngine;

public class WaveManager : MonoBehaviour
{
    private enum IntermissionStep { None, Stations, WeaponUpgrade, CodeCollection, Shop, CodeEditor, Ready }
    private const DialogueReward UnlockableFeatures =
        DialogueReward.UnlockCodingLog | DialogueReward.UnlockShop | DialogueReward.UnlockCodeCollection;

    public static WaveManager Instance { get; private set; }

    [SerializeField] private ChapterData chapterData;
    [SerializeField] private EnemySpawner enemySpawner;
    [SerializeField] private DataCollectionUI dataCollectionUI;
    [SerializeField] private CodePanel codePanel;
    [SerializeField] private Font dialogueDefaultFont;
    [SerializeField] private WaveDialogueView dialogueView;

    [Header("Feature Unlocks")]
    [SerializeField] private DialogueReward initiallyUnlockedFeatures =
        DialogueReward.UnlockShop | DialogueReward.UnlockCodeCollection;

    [Header("Enemy Stat Growth")]
    [SerializeField, Range(1f, 1.3f)] private float waveStatGrowth = 1.15f;
    [SerializeField, Min(1f)] private float chapterStatGrowth = 1.5f;
    [SerializeField] private List<ChapterData> followingChapters = new List<ChapterData>();
    private int nextChapterIndex;
    private float chapterStartMultiplier = 1f;
    public int CurrentChapterNumber { get; private set; } = 1;
    public float CurrentStatMultiplier { get; private set; } = 1f;

    private int currentWaveIndex = -1;
    private IntermissionStep intermissionStep;
    private IntermissionStep codeEditorReturnStep;
    private WaveIntermissionStations stations;
    private bool collectionFinished;
    private bool shopFinished;
    private bool upgradeFinished;
    public bool HasIntermissionWindow => intermissionStep is IntermissionStep.WeaponUpgrade
        or IntermissionStep.CodeCollection or IntermissionStep.Shop;
    internal bool CanUseIntermissionStations =>
        (intermissionStep is IntermissionStep.Stations or IntermissionStep.Ready) && !IsDialoguePlaying;
    internal bool IsNextWaveReady => intermissionStep == IntermissionStep.Ready;
    internal bool IsFinalWave => CurrentWaveNumber == TotalWaves &&
        (followingChapters == null || nextChapterIndex >= followingChapters.Count);
    public bool CanEditCode => intermissionStep == IntermissionStep.CodeEditor && !IsBattleActive && !IsDialoguePlaying;
    private const int CodingLogLimit = 9;
    private readonly Queue<string> codingLog = new Queue<string>();
    private readonly List<string> activeCodingErrors = new List<string>();
    public event Action LogChanged;
    private DialogueReward unlockedFeatures;
    public bool IsCodingLogUnlocked => (unlockedFeatures & DialogueReward.UnlockCodingLog) != 0;
    public bool IsShopUnlocked => (unlockedFeatures & DialogueReward.UnlockShop) != 0;
    public bool IsCodeCollectionUnlocked => (unlockedFeatures & DialogueReward.UnlockCodeCollection) != 0;
    public string LastRewardLog { get; private set; } = string.Empty;
    public IReadOnlyCollection<string> CodingLog => codingLog;
    public static event Action ProgressChanged;
    public static event Action WaveStarted;
    public int CurrentWaveNumber => currentWaveIndex + 1;
    public int TotalWaves => chapterData != null && chapterData.waves != null ? chapterData.waves.Count : 0;
    public string CurrentChapterName => chapterData != null ? chapterData.chapterName : string.Empty;
    public bool IsChapterComplete { get; private set; }
    public static bool IsBattleActive { get; private set; }
    private bool IsDialoguePlaying => dialogueView != null && dialogueView.IsPlaying;
    private WaveData CurrentWave => currentWaveIndex >= 0 && currentWaveIndex < TotalWaves
        ? chapterData.waves[currentWaveIndex] : null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        IsBattleActive = false;
        unlockedFeatures = initiallyUnlockedFeatures;
        stations = GetComponent<WaveIntermissionStations>();
        if (stations == null)
            stations = gameObject.AddComponent<WaveIntermissionStations>();
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        Instance = null;
        IsBattleActive = false;
    }

    private void Start()
    {
        StartWave(0);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Update()
    {
        if (Time.timeScale == 0f || enemySpawner == null || TotalWaves == 0)
            return;

        if (Input.GetKeyDown(KeyCode.F7))
        {
            if (IsChapterComplete)
                return;

            bool endsChapter = CurrentWaveNumber == TotalWaves;
            ResetForWaveDebug();
            if (endsChapter)
                AdvanceWave();
            else
                StartWave(currentWaveIndex + 1);
        }
        else if (Input.GetKeyDown(KeyCode.F8))
        {
            int index = chapterData.waves.FindIndex(wave => wave != null && wave.boss != null);
            if (index < 0 || (IsBattleActive && currentWaveIndex == index))
                return;

            ResetForWaveDebug(convertRewards: false);
            FindAnyObjectByType<Player>()?.ResetHealthForBossTest();
            StartWave(index);
        }
        else if (Input.GetKeyDown(KeyCode.F9))
        {
            JumpToTilemapPatternWave();
        }
    }

    private void JumpToTilemapPatternWave()
    {
        const int targetChapter = 2;
        const int targetIndex = 4;
        if (CurrentChapterNumber == targetChapter)
        {
            if (TotalWaves <= targetIndex || chapterData.waves[targetIndex] == null)
                return;

            ResetForWaveDebug();
            StartWave(targetIndex);
            return;
        }

        if (CurrentChapterNumber != targetChapter - 1 || followingChapters == null ||
            nextChapterIndex >= followingChapters.Count)
            return;

        ChapterData nextChapter = followingChapters[nextChapterIndex];
        if (nextChapter == null || nextChapter.waves == null ||
            nextChapter.waves.Count <= targetIndex || nextChapter.waves[targetIndex] == null)
            return;

        ResetForWaveDebug();
        CurrentStatMultiplier = chapterStartMultiplier *
            Mathf.Pow(Mathf.Clamp(waveStatGrowth, 1f, 1.3f), TotalWaves - 1);
        CompleteChapter();
        if (StartNextChapter(nextChapter, targetIndex))
            nextChapterIndex++;
    }

    private void ResetForWaveDebug(bool convertRewards = true)
    {
        dialogueView?.Cancel();
        stations.Hide();
        dataCollectionUI?.CloseForBossTest();
        codePanel?.SetOpen(false);
        intermissionStep = IntermissionStep.None;
        IsBattleActive = false;
        enemySpawner.ResetForBossTest();

        if (convertRewards)
            dataCollectionUI?.ConvertPendingRewardsToPoints();

        ProgressChanged?.Invoke();
    }
#endif

    public void StartWave(int index)
    {
        if (chapterData == null || chapterData.waves == null)
        {
            IsBattleActive = false;
            return;
        }

        if (index < 0 || IsBattleActive || IsDialoguePlaying || intermissionStep != IntermissionStep.None) return;

        if (index >= chapterData.waves.Count)
        {
            CompleteChapter();
            return;
        }

        WaveData wave = chapterData.waves[index];
        if (wave == null || enemySpawner == null)
        {
            Debug.LogError("[WaveManager] Wave data or EnemySpawner is missing.", this);
            return;
        }
        IsChapterComplete = false;
        currentWaveIndex = index;
        IsBattleActive = true;

        CurrentStatMultiplier = chapterStartMultiplier * Mathf.Pow(Mathf.Clamp(waveStatGrowth, 1f, 1.3f), index);
        WaveStarted?.Invoke();
        enemySpawner.StartWave(wave, CurrentStatMultiplier);
        GameplaySfx.Play(GameplaySound.WaveStart);
        ProgressChanged?.Invoke();
    }

    public void OnWaveEnded()
    {
        if (!IsBattleActive) return;
        IsBattleActive = false;
        ProgressChanged?.Invoke();
        collectionFinished = shopFinished = upgradeFinished = false;
        PlayDialogueThen(CurrentWave?.dialogueAfterWave, ShowStations);
    }

    private void ShowStations()
    {
        intermissionStep = IntermissionStep.Stations;
        if (stations.Show(this, !upgradeFinished,
            !collectionFinished && IsCodeCollectionUnlocked && dataCollectionUI != null && dataCollectionUI.CanOpenCollection,
            !shopFinished && IsShopUnlocked && dataCollectionUI != null && dataCollectionUI.CanOpenShop))
            return;

        FinishStations();
    }

    internal void FinishStations()
    {
        if (intermissionStep != IntermissionStep.Stations || IsDialoguePlaying)
            return;

        stations.Hide();
        if (!collectionFinished)
            dataCollectionUI?.ConvertPendingRewardsToPoints();

        // Skipping a station still advances any feature unlocks assigned to its dialogue.
        if (!collectionFinished && IsCodeCollectionUnlocked && CurrentWave?.dialogueAfterCodeCollection != null)
            GrantDialogueReward(CurrentWave.dialogueAfterCodeCollection.completionReward);
        if (!shopFinished && IsShopUnlocked && CurrentWave?.dialogueAfterShop != null)
            GrantDialogueReward(CurrentWave.dialogueAfterShop.completionReward);

        intermissionStep = IntermissionStep.None;
        OpenCodeEditor();
    }

    internal void OpenStation(WaveIntermissionStations.Station station)
    {
        if (!CanUseIntermissionStations)
            return;

        if (station == WaveIntermissionStations.Station.NextWave)
        {
            if (!IsNextWaveReady)
            {
                FinishStations();
                return;
            }

            stations.Hide();
            codePanel?.SetOpen(false);
            intermissionStep = IntermissionStep.None;
            AdvanceWave();
            return;
        }

        if (intermissionStep != IntermissionStep.Stations)
            return;

        codePanel?.SetOpen(false);
        switch (station)
        {
            case WaveIntermissionStations.Station.Upgrade:
                intermissionStep = IntermissionStep.WeaponUpgrade;
                stations.OpenUpgrade();
                break;
            case WaveIntermissionStations.Station.Collection:
                intermissionStep = IntermissionStep.CodeCollection;
                dataCollectionUI.Open();
                break;
            case WaveIntermissionStations.Station.Shop:
                intermissionStep = IntermissionStep.Shop;
                if (!dataCollectionUI.TryOpenShop())
                    TryFinishShop();
                break;
        }
    }

    internal void CloseUpgrade(bool upgraded)
    {
        if (intermissionStep != IntermissionStep.WeaponUpgrade)
            return;

        upgradeFinished = upgraded;
        ShowStations();
    }

    public bool TryFinishCodeCollection()
    {
        if (intermissionStep != IntermissionStep.CodeCollection)
            return false;

        collectionFinished = true;
        intermissionStep = IntermissionStep.Stations;
        PlayDialogueThen(CurrentWave?.dialogueAfterCodeCollection, ShowStations);
        return true;
    }

    public bool TryFinishShop()
    {
        if (intermissionStep != IntermissionStep.Shop)
            return false;

        shopFinished = true;
        intermissionStep = IntermissionStep.Stations;
        PlayDialogueThen(CurrentWave?.dialogueAfterShop, ShowStations);
        return true;
    }

    internal bool TryReopenCodeEditor()
    {
        if (!CanUseIntermissionStations || codePanel == null)
            return false;

        OpenCodeEditor(intermissionStep);
        return true;
    }

    private void OpenCodeEditor(IntermissionStep returnStep = IntermissionStep.None)
    {
        if (codePanel == null)
        {
            ShowNextWaveStation();
            return;
        }

        codeEditorReturnStep = returnStep;
        intermissionStep = IntermissionStep.CodeEditor;
        codePanel.SetOpen(true);
    }

    public void NextWave()
    {
        if (IsBattleActive || IsChapterComplete || IsDialoguePlaying)
            return;

        if (intermissionStep == IntermissionStep.Shop)
            codePanel?.CloseShop();
        else if (intermissionStep == IntermissionStep.Stations)
            FinishStations();
        else if (intermissionStep == IntermissionStep.CodeEditor)
            codePanel?.CloseCodeEditor();
    }

    public void OnCodeEditorClosed()
    {
        if (intermissionStep != IntermissionStep.CodeEditor)
            return;

        if (codeEditorReturnStep != IntermissionStep.None)
        {
            intermissionStep = codeEditorReturnStep;
            codeEditorReturnStep = IntermissionStep.None;
            return;
        }

        PlayDialogueThen(CurrentWave?.dialogueAfterCodeEditor, ShowNextWaveStation);
    }

    private void ShowNextWaveStation()
    {
        intermissionStep = IntermissionStep.Ready;
        stations.Show(this, false, false, false);
    }

    private void PlayDialogueThen(WaveDialogue dialogue, Action continuation)
    {
        if (dialogue != null && dialogue.lines != null &&
            Array.Exists(dialogue.lines, line => !string.IsNullOrWhiteSpace(line?.text)))
        {
            if (dialogueView != null && dialogueView.TryPlay(dialogue, dialogueDefaultFont, () =>
            {
                GrantDialogueReward(dialogue.completionReward);
                continuation();
            }))
                return;

            Debug.LogWarning("[WaveManager] Connect a configured Dialogue View to play this wave's dialogue.", this);
        }

        continuation();
    }

    private void GrantDialogueReward(DialogueReward reward)
    {
        DialogueReward newlyUnlocked = reward & UnlockableFeatures & ~unlockedFeatures;
        if (newlyUnlocked == DialogueReward.None)
            return;

        unlockedFeatures |= newlyUnlocked;
        var names = new List<string>();
        if ((newlyUnlocked & DialogueReward.UnlockCodingLog) != 0)
            names.Add("코딩 로그");
        if ((newlyUnlocked & DialogueReward.UnlockShop) != 0)
            names.Add("상점");
        if ((newlyUnlocked & DialogueReward.UnlockCodeCollection) != 0)
            names.Add("코드 수집창");

        LastRewardLog = $"[보상] 챕터 {CurrentChapterNumber} · 웨이브 {CurrentWaveNumber} 대사 완료 — {string.Join(", ", names)} 해금";
        Debug.Log(LastRewardLog, this);
        LogChanged?.Invoke();
    }

    public void UpdateCodingErrors(IReadOnlyList<string> errors)
    {
        if (!IsCodingLogUnlocked)
            return;

        var newErrors = new HashSet<string>(errors);
        int removedCount = activeCodingErrors.RemoveAll(error => !newErrors.Remove(error));
        if (removedCount == 0 && newErrors.Count == 0)
            return;

        foreach (string error in errors)
        {
            if (newErrors.Remove(error))
                activeCodingErrors.Add(error);
        }

        codingLog.Clear();
        for (int i = Mathf.Max(0, activeCodingErrors.Count - CodingLogLimit); i < activeCodingErrors.Count; i++)
            codingLog.Enqueue(activeCodingErrors[i]);

        LogChanged?.Invoke();
    }

    private void AdvanceWave()
    {
        if (currentWaveIndex + 1 < TotalWaves)
        {
            StartWave(currentWaveIndex + 1);
            return;
        }
        CompleteChapter();
        if (followingChapters != null && nextChapterIndex < followingChapters.Count)
        {
            ChapterData nextChapter = followingChapters[nextChapterIndex];
            if (StartNextChapter(nextChapter)) nextChapterIndex++;
        }
    }

    public bool StartNextChapter(ChapterData nextChapter) => StartNextChapter(nextChapter, 0);

    private bool StartNextChapter(ChapterData nextChapter, int waveIndex)
    {
        if (IsBattleActive || IsDialoguePlaying || !IsChapterComplete || nextChapter == null ||
            nextChapter.waves == null || waveIndex < 0 || waveIndex >= nextChapter.waves.Count ||
            nextChapter.waves[waveIndex] == null || enemySpawner == null) return false;
        // Carry the previous chapter's final stats forward; do not reset to base stats.
        chapterStartMultiplier = CurrentStatMultiplier * Mathf.Max(1f, chapterStatGrowth);
        chapterData = nextChapter;
        CurrentChapterNumber++;
        unlockedFeatures |= DialogueReward.UnlockShop;
        currentWaveIndex = -1;
        IsChapterComplete = false;
        StartWave(waveIndex);
        return true;
    }

    private void CompleteChapter()
    {
        IsChapterComplete = true;
        ProgressChanged?.Invoke();
        IsBattleActive = false;
        if (codePanel != null)
            codePanel.SetOpen(false);

        Debug.Log("[WaveManager] 챕터 종료");
    }
}
