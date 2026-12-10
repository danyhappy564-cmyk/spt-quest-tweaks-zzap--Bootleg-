using System.Reflection;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Cloners;
using SPTarkov.Server.Core.Utils.Collections;
using SPTarkov.Server.Core.Utils.Json;
using Path = System.IO.Path;


namespace sgtlaggyQuestTweaks;

public static class Constants
{
    // plain ids: the part numbers in QuestTpl moved between game versions (two quests are now called "Part 5")
    public static readonly string[] TarkovShooter = [
        "5bc4776586f774512d07cf05",
        "5bc479e586f7747f376c7da3",
        "5bc47dbf86f7741ee74e93b9",
        "5bc480a686f7741af0342e29",
        "5bc4826c86f774106d22d88b",
        "5bc4836986f7740c0152911c",
        "5bc4856986f77454c317bea7",
        "5bc4893c86f774626f5ebf3e",
    ];
    public static readonly HashSet<string> KeyClasses = [
        BaseClasses.KEY,
        BaseClasses.KEY_MECHANICAL,
        BaseClasses.KEYCARD
    ];
    public static readonly HashSet<string> HandoverCountItemBlacklist = [
        ItemTpl.RADIOTRANSMITTER_DIGITAL_SECURE_DSP_RADIO_TRANSMITTER,
        ItemTpl.BARTER_KOSA_UAV_ELECTRONIC_JAMMING_DEVICE,
        ItemTpl.SECRETEXIT_NOTE_WITH_CODE_WORD_VORON,
    ];
}

public record LocationInfo(string Name, string Id, string MongoId);

// run after every other mod so quests they add are included
[Injectable(TypePriority = int.MaxValue - 1000)]
public class Mod(QuestTweaksService service) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        service.Apply();
        return Task.CompletedTask;
    }
}

/// <summary>
/// Holds all quest modifications. Keeps a pristine copy of the quest database so the
/// whole set of tweaks can be re-applied at runtime (F12 live settings) without a restart.
/// </summary>
[Injectable(InjectionType.Singleton)]
public class QuestTweaksService(
    JsonUtil json,
    ISptLogger<QuestTweaksService> logger,
    ICloner cloner,
    ProfileHelper profileHelper,
    SaveServer saveServer,
    TimeUtil timeUtil,
    Config config,
    QuestConfig questConfig,
    TemplateTable templates,
    LocaleTable locales,
    LocationTable locationsTable
)
{
    private const string TagLocale = "kr";

    private readonly string _modDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
    private readonly object _lock = new();

    private Dictionary<MongoId, Quest>? _originalQuests;
    private List<RepeatableQuestConfig>? _originalRepeatables;

    // objective id -> labels describing what was actually relaxed on it
    private readonly Dictionary<string, List<string>> _relaxTags = [];
    // objective id -> untouched text of every objective tagged by the last apply
    private Dictionary<string, string> _taggedTexts = [];

    /// <summary>
    /// Restore the original quests and (re-)apply every tweak from the current config.
    /// Returns the locale entries (language <see cref="TagLocale"/>) that changed, so a
    /// client can merge them into its already-loaded locale.
    /// </summary>
    public Dictionary<string, string> Apply()
    {
        lock (_lock)
        {
            if (_originalQuests is null)
            {
                _originalQuests = cloner.Clone(templates.Quests)!;
                _originalRepeatables = cloner.Clone(questConfig.RepeatableQuests)!;
            }
            else
            {
                RestoreOriginals();
            }

            // quests another mod added after our first pass: remember them untouched too
            foreach (var (questId, quest) in templates.Quests)
            {
                if (!_originalQuests.ContainsKey(questId))
                {
                    _originalQuests[questId] = cloner.Clone(quest)!;
                }
            }

            _relaxTags.Clear();

            var allQuests = templates.Quests;

            if (config.Debug)
            {
                var filename = Path.Join(_modDir, "quests_before.json");
                File.WriteAllText(filename, json.Serialize(allQuests, true));
            }

            try
            {
                ModifySpecialCaseQuests(allQuests);
                ModifyQuestsNonExemptSettings(allQuests);
                ModifyQuestConditions(allQuests);
            }
            catch (Exception e)
            {
                logger.Error($"[QuestTweaks] Error modifying quests.", e);
            }

            if (config.Debug)
            {
                var filename = Path.Join(_modDir, "quests_after.json");
                File.WriteAllText(filename, json.Serialize(allQuests, true));
            }

            return ApplyLocaleTags();
        }
    }

    private void RestoreOriginals()
    {
        foreach (var (questId, quest) in _originalQuests!)
        {
            templates.Quests[questId] = cloner.Clone(quest)!;
        }

        questConfig.RepeatableQuests.Clear();
        questConfig.RepeatableQuests.AddRange(cloner.Clone(_originalRepeatables)!);
    }

    /// <summary>
    /// Objective id -> "부위 무관 · 목표 5→3" for every relaxed objective (empty when tags are off).
    /// The client plugin appends these at display time, independent of the locale served at login.
    /// </summary>
    public Dictionary<string, string> GetTagLabels()
    {
        lock (_lock)
        {
            if (!config.QualityOfLife.ShowRelaxedTag)
            {
                return [];
            }

            return _relaxTags
                .Where(kv => kv.Value.Count > 0)
                .ToDictionary(kv => kv.Key, kv => string.Join(" · ", kv.Value));
        }
    }

    /// <summary>True when quests were added to the database after the last apply (late-loading mods).</summary>
    public bool HasNewQuests()
    {
        lock (_lock)
        {
            return (_originalQuests is not null) && templates.Quests.Keys.Any(id => !_originalQuests.ContainsKey(id));
        }
    }

    /// <summary>
    /// <see cref="GetTagLabels()"/> plus the player's active repeatable (daily/weekly) objectives.
    /// Those are generated per profile with the relaxed chances, so we label what the generated
    /// objective actually lacks.
    /// </summary>
    public Dictionary<string, string> GetTagLabels(MongoId sessionId)
    {
        var labels = GetTagLabels();
        if (!config.QualityOfLife.ShowRelaxedTag || !config.GlobalConditions.AffectRepeatables || sessionId.IsEmpty)
        {
            return labels;
        }

        PmcData? pmc;
        try
        {
            pmc = profileHelper.GetPmcProfile(sessionId);
        }
        catch (Exception ex)
        {
            logger.Debug($"[QuestTweaks] no profile for {sessionId}: {ex.Message}");
            return labels;
        }

        foreach (var group in pmc?.RepeatableQuests ?? [])
        {
            var configId = questConfig.RepeatableQuests.FirstOrDefault(c => c.Name == group.Name)?.Id ?? group.Id;
            if (configId is null)
            {
                continue;
            }

            foreach (var quest in group.ActiveQuests ?? [])
            {
                foreach (var objective in quest.Conditions?.AvailableForFinish ?? [])
                {
                    var repeatableLabels = GetRepeatableLabels(configId.Value, objective);
                    if (repeatableLabels.Count > 0)
                    {
                        labels[objective.Id.ToString()] = string.Join(" · ", repeatableLabels);
                    }
                }
            }
        }

        return labels;
    }

    private List<string> GetRepeatableLabels(MongoId configId, QuestCondition objective)
    {
        List<string> labels = [];
        if (objective.ConditionType == "HandoverItem" || objective.ConditionType == "FindItem")
        {
            if (ShouldModifyCondition(configId, "RemoveFindInRaid") && (objective.OnlyFoundInRaid != true))
            {
                labels.Add("FIR 불필요");
            }
            return labels;
        }

        var kills = objective.Counter?.Conditions?.FirstOrDefault(c => c.ConditionType == "Kills");
        if (kills is null)
        {
            return labels;
        }

        if (ShouldModifyCondition(configId, "RemoveTarget")
            && ((kills.Target?.Item == "Any") || ((kills.Target?.Item is null) && !(kills.Target?.List?.Count > 0))))
        {
            labels.Add("대상 무관");
        }
        if (ShouldModifyCondition(configId, "RemoveWeapon") && !(kills.Weapon?.Count > 0) && !(kills.WeaponCaliber?.Count > 0))
        {
            labels.Add("무기 무관");
        }
        if (ShouldModifyCondition(configId, "RemoveBodyPart") && !(kills.BodyPart?.Count > 0))
        {
            labels.Add("부위 무관");
        }
        if (ShouldModifyCondition(configId, "RemoveDistance") && !(kills.Distance?.Value > 0))
        {
            labels.Add("거리 무관");
        }
        return labels;
    }

    /// <summary>
    /// Opt-in (QualityOfLife.applyToExistingProgress): some relaxations only reach data created after
    /// they were turned on, because the value was copied into the profile. Fix those copies in the
    /// player's profile: running quest wait timers, already generated repeatables, and a stored
    /// "Locked" status on Lightkeeper. Backs the profile up first. Not reversible.
    /// Returns the number of changes made.
    /// </summary>
    public int FixProfile(MongoId sessionId)
    {
        if (!config.QualityOfLife.ApplyToExistingProgress || sessionId.IsEmpty)
        {
            return 0;
        }

        lock (_lock)
        {
            SptProfile? profile;
            try
            {
                profile = saveServer.GetProfile(sessionId);
            }
            catch (Exception ex)
            {
                logger.Debug($"[QuestTweaks] no profile for {sessionId}: {ex.Message}");
                return 0;
            }

            var pmc = profile?.CharacterData?.PmcData;
            if (pmc is null)
            {
                return 0;
            }

            var fixes = CollectProfileFixes(pmc, timeUtil.GetTimeStamp());
            if (fixes.Count == 0)
            {
                return 0;
            }

            try
            {
                var backupDir = Path.Join(_modDir, "backups");
                Directory.CreateDirectory(backupDir);
                var backupFile = Path.Join(backupDir, $"{sessionId}-{DateTime.Now:yyyyMMdd-HHmmss}.json");
                File.WriteAllText(backupFile, json.Serialize(profile, true));
            }
            catch (Exception ex)
            {
                logger.Error($"[QuestTweaks] profile backup failed, existing quests left untouched: {ex.Message}");
                return 0;
            }

            foreach (var (description, apply) in fixes)
            {
                apply();
                logger.Info($"[QuestTweaks] existing progress: {description}");
            }

            try
            {
                saveServer.SaveProfileAsync(sessionId).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                logger.Warning($"[QuestTweaks] profile save failed (changes stay in memory until the next save): {ex.Message}");
            }

            return fixes.Count;
        }
    }

    public List<(string Description, Action Apply)> CollectProfileFixes(PmcData pmc, long now)
    {
        List<(string, Action)> fixes = [];

        if (config.QualityOfLife.RemoveTimeGates)
        {
            foreach (var status in pmc.Quests ?? [])
            {
                if ((status.Status == QuestStatusEnum.AvailableAfter) && (status.AvailableAfter > now))
                {
                    var s = status;
                    fixes.Add(($"wait timer cleared for quest {s.QId}", () => s.AvailableAfter = now));
                }
            }
        }

        void Unlock(MongoId questId, bool enabled)
        {
            var locked = pmc.Quests?.FirstOrDefault(q => (q.QId == questId) && (q.Status == QuestStatusEnum.Locked));
            if (enabled && (locked is not null))
            {
                fixes.Add(($"stored Locked status removed for quest {questId}", () => pmc.Quests!.Remove(locked)));
            }
        }
        Unlock(QuestTpl.NETWORK_PROVIDER_PART_1, config.SpecialCases.LightkeeperOnlyRequireLevel > 0);

        if (!config.GlobalConditions.AffectRepeatables)
        {
            return fixes;
        }

        foreach (var group in pmc.RepeatableQuests ?? [])
        {
            var configId = questConfig.RepeatableQuests.FirstOrDefault(c => c.Name == group.Name)?.Id ?? group.Id;
            if (configId is null)
            {
                continue;
            }
            var cfg = configId.Value;

            foreach (var quest in group.ActiveQuests ?? [])
            {
                foreach (var objective in quest.Conditions?.AvailableForFinish ?? [])
                {
                    var o = objective;
                    if ((o.ConditionType == "HandoverItem" || o.ConditionType == "FindItem")
                        && ShouldModifyCondition(cfg, "RemoveFindInRaid") && (o.OnlyFoundInRaid == true))
                    {
                        fixes.Add(($"FIR removed from repeatable objective {o.Id}", () => o.OnlyFoundInRaid = false));
                    }

                    var kills = o.Counter?.Conditions?.FirstOrDefault(c => c.ConditionType == "Kills");
                    if (kills is null)
                    {
                        continue;
                    }

                    if (ShouldModifyCondition(cfg, "RemoveBodyPart") && (kills.BodyPart?.Count > 0))
                    {
                        fixes.Add(($"body part removed from repeatable objective {o.Id}", () => kills.BodyPart!.Clear()));
                    }
                    if (ShouldModifyCondition(cfg, "RemoveWeapon") && ((kills.Weapon?.Count > 0) || (kills.WeaponCaliber?.Count > 0)))
                    {
                        fixes.Add(($"weapon removed from repeatable objective {o.Id}", () =>
                        {
                            kills.Weapon?.Clear();
                            kills.WeaponCaliber?.Clear();
                        }));
                    }
                    if (ShouldModifyCondition(cfg, "RemoveDistance") && (kills.Distance?.Value > 0))
                    {
                        fixes.Add(($"distance removed from repeatable objective {o.Id}", () =>
                            kills.Distance = new CounterConditionDistance { CompareMethod = ">=", Value = 0 }));
                    }
                    if (ShouldModifyCondition(cfg, "RemoveTarget")
                        && ((kills.SavageRole?.Count > 0) || (kills.Target?.List?.Count > 0)
                            || ((kills.Target?.Item is not null) && (kills.Target.Item != "Any"))))
                    {
                        fixes.Add(($"target removed from repeatable objective {o.Id}", () =>
                        {
                            kills.SavageRole?.Clear();
                            kills.Target = new ListOrT<string>(null, "Any");
                        }));
                    }
                }
            }
        }

        return fixes;
    }

    private void AddTag(string objectiveId, string label)
    {
        if (!_relaxTags.TryGetValue(objectiveId, out var labels))
        {
            labels = [];
            _relaxTags[objectiveId] = labels;
        }

        if (!labels.Contains(label))
        {
            labels.Add(label);
        }
    }

    /// <summary>
    /// Objective texts live inside each quest (quest.Localization), not in the global locale files.
    /// The quests were just restored from the untouched copies, so only this round's tags are added here.
    /// </summary>
    private Dictionary<string, string> ApplyLocaleTags()
    {
        // put back (on the client) every text the previous round tagged
        var changes = new Dictionary<string, string>(_taggedTexts);
        _taggedTexts = [];

        if (!config.QualityOfLife.ShowRelaxedTag)
        {
            return changes;
        }

        foreach (var quest in templates.Quests.Values)
        {
            if (quest.Localization is null || !quest.Localization.TryGetValue(TagLocale, out var texts) || texts is null)
            {
                continue;
            }

            foreach (var objective in quest.Conditions.AvailableForFinish ?? [])
            {
                string id = objective.Id;
                if (!_relaxTags.TryGetValue(id, out var labels) || labels.Count == 0
                    || !texts.TryGetValue(id, out var original) || string.IsNullOrEmpty(original))
                {
                    continue;
                }

                var text = $"{original} [퀘스트 완화됨: {string.Join(" · ", labels)}]";
                texts[id] = text;
                _taggedTexts[id] = original;
                changes[id] = text;
            }
        }

        logger.Info($"[QuestTweaks] tagged {_taggedTexts.Count} relaxed quest objectives ({TagLocale})");
        return changes;
    }

    private void ModifySpecialCaseQuests(Dictionary<MongoId, Quest> quests)
    {
        if (config.SpecialCases.LightkeeperOnlyRequireLevel > 0)
        {
            var conditions = quests[QuestTpl.NETWORK_PROVIDER_PART_1].Conditions.AvailableForStart!;
            var reuseId = conditions[0].Id;
            conditions.Clear();
            conditions.Add(new QuestCondition
            {
                Id = reuseId,
                ConditionType = "Level",
                CompareMethod = ">=",
                Value = config.SpecialCases.LightkeeperOnlyRequireLevel,
                DynamicLocale = false,
                // Index = 0,
                // GlobalQuestCounterId = "",
                // ParentId = "",
                // VisibilityConditions = []
            });
        }

        if (config.SpecialCases.TarkovShooterM10)
        {
            foreach (var questId in Constants.TarkovShooter)
            {
                if (!quests.TryGetValue(questId, out var shooterQuest))
                {
                    continue;
                }

                var conditions = shooterQuest.Conditions.AvailableForFinish!;
                foreach (var objective in conditions)
                {
                    if (objective.ConditionType != "CounterCreator")
                    {
                        continue;
                    }

                    foreach (var condition in objective.Counter!.Conditions!)
                    {
                        if (condition.ConditionType != "Kills" && condition.ConditionType != "Shots")
                        {
                            continue;
                        }

                        condition.Weapon ??= [];
                        if (condition.Weapon.Count == 0)
                        {
                            continue; // no weapon restriction, nothing to extend
                        }
                        condition.Weapon.Add(ItemTpl.SNIPERRIFLE_SAKO_TRG_M10_338_LM_BOLTACTION_SNIPER_RIFLE);
                        AddTag(objective.Id, "TRG M10 허용");
                    }
                }
            }
        }
    }

    private void ModifyQuestsNonExemptSettings(Dictionary<MongoId, Quest> quests)
    {
        if (!(config.QualityOfLife.RevealAllQuestObjectives
              || config.QualityOfLife.RevealUnknownRewards
              || config.QualityOfLife.RemoveTimeGates))
        {
            return;
        }

        foreach (var quest in quests.Values)
        {
            var objectives = quest.Conditions.AvailableForFinish!;

            // story quests reveal their steps one by one; finishing them out of order would break the chapter
            if (config.QualityOfLife.RevealAllQuestObjectives && (quest.IsStoryQuest != true))
            {
                foreach (var objective in objectives)
                {
                    objective.VisibilityConditions?.Clear();
                }
            }

            if (config.QualityOfLife.RevealUnknownRewards)
            {
                if (quest.Rewards is not null && quest.Rewards.TryGetValue("Success", out var successRewards))
                {
                    foreach (var reward in successRewards)
                    {
                        reward.Unknown = false;
                    }
                }
            }

            if (config.QualityOfLife.RemoveTimeGates)
            {
                foreach (var prereq in quest.Conditions.AvailableForStart!)
                {
                    if (prereq.AvailableAfter is not null)
                    {
                        prereq.AvailableAfter = 0;
                    }
                }
            }
        }
    }

    private bool CounterConditionIsOnlyTransit(QuestConditionCounterCondition condition)
    {
        return (condition.ConditionType == "ExitStatus")
               && (condition.Status?.Count == 1)
               && condition.Status.Contains("Transit");
    }

    private bool ObjectiveIsSingleSurvive(QuestCondition objective)
    {
        return (objective.ConditionType == "CounterCreator")
               && (objective.Value == 1)
               && (objective.Counter?.Conditions?.Any(
                   (cond) => ((cond.ConditionType == "ExitStatus")
                              && (cond.Status?.Contains("Survived") ?? false))) ?? false);
    }

    private void ModifyQuestConditions(Dictionary<MongoId, Quest> quests)
    {
        var shouldModifyConditions = config.GlobalConditions.AnyChanged
                                     || (config.QuestOverrides.Count > 0);
        if (!shouldModifyConditions)
        {
            return;
        }

        var items = templates.Items;
        var enLocale = locales.Global["en"].Value!;

        var locations = locationsTable.GetDictionary().Values
            .Where(loc => loc.Base?.Enabled ?? false)
            .Select(
                (loc) =>
                {
                    string? name;
                    if (!enLocale.TryGetValue(loc.Base.Id, out name))
                    {
                        if (!enLocale.TryGetValue($"{loc.Base.IdField} Name", out name))
                        {
                            return null;
                        }
                    }
                    return new LocationInfo(
                        // Terminal/Lab are undefined using ‘.Id’, need to get "proper" name
                        name,
                        loc.Base.Id,
                        loc.Base.IdField
                    );
                }
            )
            .Where(info => (info is not null))
            .ToList();
        // special-case factory night because it’s not enabled and name in locale is "Night Factory"
        var factoryNight = locationsTable.GetLocation(nameof(ELocationName.factory4_night))!.Base;
        locations.Add(new LocationInfo(
            "Factory",
            factoryNight.Id,
            factoryNight.IdField
        ));

        foreach (var (questId, quest) in quests)
        {
            var objectives = quest.Conditions.AvailableForFinish!;
            var conditions = config.GetConditionsWithOverrides(questId);
            var isStory = quest.IsStoryQuest == true;
            Dictionary<string, string>? enTexts = null;
            quest.Localization?.TryGetValue("en", out enTexts);

            if (conditions.RemoveTransit!.Value && !conditions.RemoveInOneRaid!.Value)
            {
                conditions.RemoveInOneRaid = (
                    (quest.Location == "marathon") // explicitly marked as transit task
                    || (objectives.Any(
                        (obj) => (
                            (obj.ConditionType == "CounterCreator")
                            && (obj.Counter?.Conditions?.Any(CounterConditionIsOnlyTransit) ?? false)
                        )
                    ))
                );
            }

            HashSet<MongoId> objectivesToRemove = [];

            foreach (var objective in objectives)
            {
                if ((objective.OneSessionOnly ?? false) && conditions.RemoveInOneRaid!.Value)
                {
                    AddTag(objective.Id, "한 판 제한 없음");
                    objective.OneSessionOnly = false;
                }

                if (objective.ConditionType == "HandoverItem" || objective.ConditionType == "FindItem")
                {
                    if (conditions.RemoveFindInRaid!.Value)
                    {
                        if (objective.OnlyFoundInRaid == true)
                        {
                            AddTag(objective.Id, "FIR 불필요");
                        }
                        objective.OnlyFoundInRaid = false;
                    }

                    if (!ObjectiveTargetItemIsQuestOrSpecial(objective))
                    {
                        SetObjectiveValue(objective, conditions, "HandoverItem", "수량", objectivesToRemove);
                    }
                }

                if (objective.ConditionType == "LeaveItemAtLocation")
                {
                    SetPlantTime(objective, conditions.PlantItemTime);

                    if (!ObjectiveTargetItemIsQuestOrSpecial(objective))
                    {
                        SetObjectiveValue(objective, conditions, "PlantItem", "수량", objectivesToRemove);
                    }
                }

                if (objective.ConditionType == "PlaceBeacon")
                {
                    SetPlantTime(objective, conditions.PlaceProtectTime);

                    if (!ObjectiveTargetItemIsQuestOrSpecial(objective))
                    {
                        SetObjectiveValue(objective, conditions, "PlaceProtect", "수량", objectivesToRemove);
                    }
                }

                if (objective.ConditionType != "CounterCreator")
                {
                    continue;
                }

                if (conditions.RemoveTransit!.Value
                    && (objective.Counter?.Conditions?.Any(CounterConditionIsOnlyTransit) ?? false)
                )
                {
                    objectivesToRemove.Add(objective.Id);
                }

                if (conditions.RemoveZone!.Value && !conditions.RemoveMap!.Value)
                {
                    var zoneCond = objective.Counter!.Conditions!.Find(
                        cond => cond.ConditionType == "InZone");
                    var mapCond = objective.Counter.Conditions.Find(
                        cond => cond.ConditionType == "Location");

                    if ((zoneCond is not null) && (mapCond is null))
                    {
                        foreach (var loc in locations)
                        {
                            if (quest.Location == loc!.MongoId
                                || ((enTexts is not null)
                                    && enTexts.TryGetValue(objective.Id, out var objectiveText)
                                    && (objectiveText?.Contains(loc.Name) ?? false)))
                            {
                                if (zoneCond.ConditionType == "InZone")
                                {
                                    zoneCond.Zones = null;
                                    zoneCond.ConditionType = "Location";
                                    zoneCond.Target = new ListOrT<string>([loc.Id], null);
                                    AddTag(objective.Id, "구역→맵 전체");
                                }
                                // already replaced, support Factory and Ground Zero variants
                                else
                                {
                                    zoneCond.Target!.List!.Add(loc.Id);
                                }
                            }
                        }
                    }
                }

                objective.Counter!.Conditions!.RemoveAll(cond =>
                {
                    string? label = null;
                    if (conditions.RemoveSelfHealthEffect!.Value && (cond.ConditionType == "HealthEffect"))
                    {
                        label = "본인 상태 무관";
                    }
                    else if (conditions.RemoveSelfGear!.Value && (cond.ConditionType == "Equipment"))
                    {
                        label = "착용 장비 무관";
                    }
                    else if (conditions.RemoveMap!.Value && (cond.ConditionType == "Location"))
                    {
                        label = "맵 무관";
                    }
                    else if (conditions.RemoveZone!.Value && (cond.ConditionType == "InZone"))
                    {
                        label = "구역 무관";
                    }

                    if (label is null)
                    {
                        return false;
                    }
                    AddTag(objective.Id, label);
                    return true;
                });

                // auto-complete counters that no longer have an "action" condition
                if (objective.Counter.Conditions.TrueForAll(cond =>
                    cond.ConditionType == "Equipment"
                    || cond.ConditionType == "Location"
                    || cond.ConditionType == "InZone"))
                {
                    objectivesToRemove.Add(objective.Id);
                    continue;
                }

                var valueBeforeElimination = objective.Value;

                foreach (var condition in objective.Counter.Conditions)
                {
                    if (condition.ConditionType != "Shots" && condition.ConditionType != "Kills")
                    {
                        continue;
                    }

                    if (condition.ConditionType == "Kills")
                    {
                        objective.Value = config.GetNewObjectiveValue(conditions, "Elimination", objective.Value);
                        if (objective.Value == 0)
                        {
                            objectivesToRemove.Add(objective.Id);
                        }
                    }

                    if (conditions.RemoveTarget!.Value)
                    {
                        if ((condition.SavageRole?.Count > 0)
                            || (condition.Target?.List?.Count > 0)
                            || ((condition.Target?.Item is not null) && (condition.Target.Item != "Any")))
                        {
                            AddTag(objective.Id, "대상 무관");
                        }
                        condition.SavageRole?.Clear();
                        condition.Target = new ListOrT<string>(null, "Any");
                    }

                    if (conditions.RemoveWeapon!.Value)
                    {
                        if ((condition.Weapon?.Count > 0) || (condition.WeaponCaliber?.Count > 0))
                        {
                            AddTag(objective.Id, "무기 무관");
                        }
                        condition.Weapon?.Clear();
                        condition.WeaponCaliber?.Clear();
                    }

                    if (conditions.RemoveWeaponMods!.Value)
                    {
                        if ((condition.WeaponModsExclusive?.Any() == true) || (condition.WeaponModsInclusive?.Any() == true))
                        {
                            AddTag(objective.Id, "부착물 무관");
                        }
                        condition.WeaponModsExclusive = [];
                        condition.WeaponModsInclusive = [];
                    }

                    if (conditions.RemoveEnemyHealthEffect!.Value)
                    {
                        if ((condition.EnemyHealthEffects?.Count > 0) || (condition.EnemyHealthBuffs?.Count > 0))
                        {
                            AddTag(objective.Id, "적 상태 무관");
                        }
                        condition.EnemyHealthEffects?.Clear();
                        condition.EnemyHealthBuffs?.Clear();
                    }

                    if (conditions.RemoveEnemyGear!.Value)
                    {
                        if ((condition.EnemyEquipmentExclusive?.Any() == true) || (condition.EnemyEquipmentInclusive?.Any() == true))
                        {
                            AddTag(objective.Id, "적 장비 무관");
                        }
                        condition.EnemyEquipmentExclusive = [];
                        condition.EnemyEquipmentInclusive = [];
                    }

                    if (conditions.RemoveBodyPart!.Value)
                    {
                        if (condition.BodyPart?.Count > 0)
                        {
                            AddTag(objective.Id, "부위 무관");
                        }
                        condition.BodyPart?.Clear();
                    }

                    if (conditions.RemoveDistance!.Value)
                    {
                        if (condition.Distance?.Value > 0)
                        {
                            AddTag(objective.Id, "거리 무관");
                        }
                        condition.Distance = new CounterConditionDistance
                        {
                            CompareMethod = ">=",
                            Value = 0
                        };
                    }

                    if (conditions.RemoveTime!.Value && (condition.Daytime is not null))
                    {
                        if ((condition.Daytime.From != 0) || (condition.Daytime.To != 0))
                        {
                            AddTag(objective.Id, "시간대 무관");
                        }
                        condition.Daytime = new DaytimeCounter
                        {
                            From = 0,
                            To = 0
                        };
                    }
                }

                if (objective.Value != valueBeforeElimination)
                {
                    AddTag(objective.Id, $"목표 {valueBeforeElimination}→{objective.Value}");
                }
            }

            if (isStory)
            {
                // other chapters, notes and story variables follow these objectives: relax them, never drop them
                foreach (var objective in objectives.Where(o => objectivesToRemove.Contains(o.Id) && (o.Value == 0)))
                {
                    objective.Value = 1;
                }
                objectivesToRemove.Clear();
            }

            if (objectivesToRemove.Count > 0)
            {
                objectives.RemoveAll((objective) => objectivesToRemove.Contains(objective.Id));

                foreach (var objective in objectives)
                {
                    objective.VisibilityConditions?.RemoveAll(
                        (cond) => (
                            (cond.ConditionType == "CompleteCondition")
                            && objectivesToRemove.Contains(cond.Target!)
                        )
                    );
                }
            }

            if (conditions.RemoveSurviveAfter!.Value && !isStory
                && objectives.Any((obj) => (!ObjectiveIsSingleSurvive(obj)))
            )
            {
                QuestCondition? survive;
                try
                {
                    survive = objectives.SingleOrDefault(ObjectiveIsSingleSurvive);
                }
                catch (InvalidOperationException)
                {
                    survive = null;
                }

                if (survive is not null)
                {
                    objectives.Remove(survive);
                }
            }
        }

        if (!config.GlobalConditions.AffectRepeatables)
        {
            return;
        }

        foreach (var quest in questConfig.RepeatableQuests)
        {
            var conditions = config.GetConditionsWithOverrides(quest.Id);

            if (conditions.RemoveFindInRaid!.Value)
            {
                foreach (var completion in quest.QuestConfig.CompletionConfig)
                {
                    completion.RequiredItemsAreFiR = false;
                }
            }

            var elims = quest.QuestConfig.Elimination;
            if (elims is null)
            {
                continue;
            }

            foreach (var elim in elims)
            {
                if (conditions.RemoveTarget!.Value)
                {
                    elim.Targets = [new ProbabilityObject<string, BossInfo> {
                        Key = "Any",
                        RelativeProbability = 1,
                        Data = new BossInfo{
                            IsBoss = false,
                            IsPmc = false
                        }
                    }];
                }

                if (conditions.RemoveWeapon!.Value)
                {
                    elim.WeaponCategoryRequirementChance = 0;
                    elim.WeaponRequirementChance = 0;
                }

                if (conditions.RemoveBodyPart!.Value)
                {
                    elim.BodyPartChance = 0;
                }

                if (conditions.RemoveDistance!.Value)
                {
                    elim.DistanceProbability = 0;
                }
            }
        }
    }

    private bool ShouldModifyCondition(MongoId questId, string condition)
    {
        var prop = typeof(ConditionsConfig).GetProperty(condition)!;
        return (prop.GetValue(config.GetConditionsWithOverrides(questId)) as bool?) ?? false;
    }

    private void SetObjectiveValue(QuestCondition objective, ConditionsConfig conditions, string condition,
        string label, HashSet<MongoId> objectivesToRemove)
    {
        var oldValue = objective.Value;
        objective.Value = config.GetNewObjectiveValue(conditions, condition, objective.Value);
        if (objective.Value == 0)
        {
            objectivesToRemove.Add(objective.Id);
        }
        else if (objective.Value != oldValue)
        {
            AddTag(objective.Id, $"{label} {oldValue}→{objective.Value}");
        }
    }

    private void SetPlantTime(QuestCondition objective, int? newTime)
    {
        if (newTime is null || newTime < 0)
        {
            return;
        }
        if (objective.PlantTime != newTime)
        {
            AddTag(objective.Id, $"설치 {objective.PlantTime}→{newTime}초");
        }
        objective.PlantTime = newTime;
    }

    private bool ObjectiveTargetItemIsQuestOrSpecial(QuestCondition objective)
    {
        TemplateItem? item;
        if (objective.Target is null)
        {
            return false;
        }
        if (objective.Target.IsList)
        {
            templates.Items.TryGetValue(objective.Target.List![0], out item);
        }
        else
        {
            templates.Items.TryGetValue(objective.Target.Item!, out item);
        }

        if (item is null)
        {
            return false;
        }

        return (item.Properties!.QuestItem == true)
               || Constants.KeyClasses.Contains(item.Parent)
               || Constants.HandoverCountItemBlacklist.Contains(item.Id);
    }
}
