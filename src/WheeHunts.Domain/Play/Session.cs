using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Play;

public enum SessionStatus { Active, Ended }

/// <summary>One phone in a Session. Anonymous: an id, a token hash and the Character it plays.</summary>
public sealed class Device
{
    // Required by EF Core.
    private Device() { }

    internal Device(Guid id, string tokenHash, string? characterId, DateTimeOffset joinedAt)
    {
        Id = id;
        TokenHash = tokenHash;
        CharacterId = characterId;
        JoinedAt = joinedAt;
    }

    public Guid Id { get; private set; }

    public string TokenHash { get; private set; } = null!;

    public string? CharacterId { get; internal set; }

    public DateTimeOffset JoinedAt { get; private set; }
}

/// <summary>The result of an attempt on a puzzle block. <see cref="Feedback"/> is a stable code.</summary>
public sealed record AttemptOutcome(AttemptStatus Status, string? Feedback);

/// <summary>
/// One play-through of a Hunt, shared by every phone that joined it (design document section 3.1).
/// It pins a snapshot of the Blueprint, holds the shared State, and applies player actions through the rules
/// engine. Every change bumps <see cref="Version"/>, which the database uses as an optimistic concurrency
/// token: two phones acting at once cannot overwrite each other, the loser simply retries.
/// Methods validate before they change anything, so a rejected action leaves the Session untouched.
/// </summary>
public sealed class Session
{
    public const int MaxDevices = 20;

    private readonly List<Device> _devices = [];
    private PlayContent? _content;
    private SessionState? _state;
    private Journal? _journal;

    // Required by EF Core.
    private Session() { }

    public Guid Id { get; private set; }

    public Guid HuntId { get; private set; }

    /// <summary>The parent who started it.</summary>
    public Guid OwnerId { get; private set; }

    public string JoinCode { get; private set; } = null!;

    public SessionStatus Status { get; private set; }

    /// <summary>Incremented by every change to the shared game. The concurrency token.</summary>
    public long Version { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// When a phone last did something that counts: joined, opened a scene, tried a puzzle, used an item, chose a role
    /// (and when the host calls <see cref="Touch"/>, for taking and dropping). Only an idle game ends by itself.
    /// </summary>
    public DateTimeOffset LastActivityAt { get; private set; }

    /// <summary>A game nobody has touched for this long can be ended by the host (design document 3.7).</summary>
    public static readonly TimeSpan DefaultIdleTimeout = TimeSpan.FromHours(12);

    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>The Blueprint as it was when the Session started (see <see cref="PlayContent"/>). Stored as jsonb.</summary>
    public string SnapshotJson { get; private set; } = null!;

    /// <summary>The shared State (see <see cref="SessionStateJson"/>). Stored as jsonb.</summary>
    public string StateJson { get; private set; } = null!;

    /// <summary>What has been revealed so far (see <see cref="Journal"/>). Stored as jsonb.</summary>
    public string JournalJson { get; private set; } = null!;

    public IReadOnlyList<Device> Devices => _devices;

    private PlayContent Content => _content ??= PlayContent.Parse(SnapshotJson);

    private SessionState State => _state ??= ParseState(StateJson);

    private Journal Reveals => _journal ??= Journal.Parse(JournalJson);

    /// <summary>
    /// Starts a game on a Hunt. The game plays a copy of the hunt as it is now, so editing the hunt later never
    /// changes a game in progress.
    /// </summary>
    public static Session Start(Plan hunt, string joinCode, DateTimeOffset now)
    {
        if (hunt.Scenes.Count == 0)
        {
            throw new DomainException("hunt.empty", "A session needs a hunt with at least one scene.");
        }

        return new Session
        {
            Id = Guid.CreateVersion7(),
            HuntId = hunt.Id,
            OwnerId = hunt.OwnerId,
            JoinCode = joinCode,
            Status = SessionStatus.Active,
            Version = 1,
            CreatedAt = now,
            LastActivityAt = now,
            SnapshotJson = PlayContent.Snapshot(hunt),
            StateJson = SessionStateJson.ToJson(StartingState(hunt)).ToJsonString(),
            JournalJson = Journal.Empty.ToJson(),
        };
    }

    /// <summary>
    /// The state a game starts in: the items the Blueprint places on a Scene's floor or in a Character's inventory.
    /// A place that no longer exists is skipped (the Blueprint drops those itself, this is only a safeguard).
    /// </summary>
    private static SessionState StartingState(Plan blueprint)
    {
        var state = new SessionState();
        var scenes = blueprint.Scenes.Select(s => s.Id.ToString()).ToHashSet(StringComparer.Ordinal);
        var roles = blueprint.Characters;
        var characters = roles.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        if (CharacterParser.NeedsDefaultRole(roles))
        {
            characters.Add(PlayContent.ImplicitCharacterId);
        }

        // A role that starts in a Scene is already there.
        foreach (var role in roles)
        {
            if (role.StartScene is { } start && scenes.Contains(start))
            {
                state.PlaceCharacter(role.Id, start);
            }
        }

        foreach (var item in blueprint.Items)
        {
            foreach (var place in item.Start)
            {
                if (place.SceneId is not null && scenes.Contains(place.SceneId))
                {
                    state.Add($"scene/{place.SceneId}", item.Id, place.Count);
                }
                else if (place.CharacterId is not null && characters.Contains(place.CharacterId))
                {
                    state.Add($"character/{place.CharacterId}", item.Id, place.Count);
                }
            }
        }

        return state;
    }

    // ---- Joining ----

    /// <summary>
    /// Adds a phone. It starts as the one role that can be picked at the start when there is only one, and as the
    /// default role when there is none (no roles, or every role starts in a Scene). With a choice it has no role yet.
    /// </summary>
    public Device Join(string tokenHash, DateTimeOffset now)
    {
        RequireActive();
        if (_devices.Count >= MaxDevices)
        {
            throw new DomainException("play.session.full", "This session already has the maximum number of phones.", kind: DomainErrorKind.Conflict);
        }

        var pickable = Content.PickableAtStart;
        var only = pickable.Count switch
        {
            0 => Content.Characters.Any(c => c.Id == PlayContent.ImplicitCharacterId) ? PlayContent.ImplicitCharacterId : null,
            1 => pickable[0].Id,
            _ => null,
        };
        var device = new Device(Guid.CreateVersion7(), tokenHash, only, now);
        _devices.Add(device);
        Touch(now);
        return device;
    }

    /// <summary>
    /// A phone scanned the join or start code: it joins and lands in the game's start Scene (design document 3.7, "one scan
    /// to play"), running the rules of that Scene opening. A phone that has a role (the only one that can be picked, or the
    /// default role) is in the start Scene at once, unless its role is already somewhere (a team that has moved on: the
    /// phone is with the team, because a role has one place). A phone that must choose a role has none yet; it is shown the
    /// start Scene (see <see cref="View"/>) and enters it when it chooses (<see cref="ChooseCharacter(Device, string, DateTimeOffset)"/>).
    /// </summary>
    public Device Arrive(string tokenHash, DateTimeOffset now)
    {
        var device = Join(tokenHash, now);
        EnterStartScene(device, now);
        return device;
    }

    /// <summary>Opens the start Scene for a phone whose role is not anywhere yet. Does nothing otherwise.</summary>
    private void EnterStartScene(Device device, DateTimeOffset now)
    {
        if (device.CharacterId is { } character && CurrentScene(character) is null && Content.StartSceneId is { } start
            && Content.FindScene(start) is not null)
        {
            OpenScene(device, start, now);
        }
    }

    /// <summary>
    /// A phone takes a role from a picker: like <see cref="ChooseCharacter(Device, string)"/>, and then the phone enters
    /// the start Scene as that role if the role has not been anywhere yet (running the rules of that Scene opening). This
    /// is how a phone with no role takes one in the start Scene, and how a phone that is in the start Scene hands its role
    /// over and takes a new one. A role that has moved to another Scene cannot be taken from here: bring it back first.
    /// </summary>
    public void ChooseCharacter(Device device, string characterId, DateTimeOffset now)
    {
        ChooseCharacter(device, characterId);
        Touch(now);
        EnterStartScene(device, now);
    }

    /// <summary>Records that someone did something, so an idle game can be told from a busy one.</summary>
    public void Touch(DateTimeOffset now)
    {
        if (now > LastActivityAt)
        {
            LastActivityAt = now;
        }
    }

    /// <summary>Whether the game is still active but nobody has done anything for <paramref name="idleFor"/>.</summary>
    public bool IsIdle(DateTimeOffset now, TimeSpan idleFor) =>
        Status == SessionStatus.Active && now - LastActivityAt >= idleFor;

    public void ChooseCharacter(Device device, string characterId)
    {
        RequireActive();
        var target = Content.Characters.FirstOrDefault(c => c.Id == characterId);
        // The default role is given to a phone, never chosen: it is not a role players can take or go back to.
        if (target is null || (Content.IsDefaultRole(characterId) && device.CharacterId != characterId))
        {
            throw new DomainException("play.character.unknown", "There is no such character in this game.");
        }

        if (device.CharacterId is not { } current)
        {
            // From the start, only a role that does not start in a Scene and is not off in another Scene can be picked.
            // A role that has moved away has to be brought back to the start Scene first.
            if (target.StartScene is not null || EffectiveScene(characterId) != Content.StartSceneId)
            {
                throw new DomainException("play.character.elsewhere", "That character is somewhere else in the game.", kind: DomainErrorKind.Conflict);
            }
        }
        else if (current != characterId && EffectiveScene(characterId) != EffectiveScene(current))
        {
            // A phone that already plays someone can only swap with a Character who is where it is: taking a role that
            // is elsewhere would move the phone to a different Scene.
            throw new DomainException("play.character.elsewhere", "That character is somewhere else in the game.", kind: DomainErrorKind.Conflict);
        }

        // The default role is shared by every phone on it and nobody can go back to it, so whatever it carried is put
        // down where it stands. The new role starts from its own inventory and the items wait on the floor.
        if (device.CharacterId is { } leaving && leaving != characterId && Content.IsDefaultRole(leaving))
        {
            PutDownEverythingHeldBy(leaving);
        }

        device.CharacterId = characterId;
    }

    /// <summary>Moves everything a Character carries to the floor of the Scene they are in, and saves the change.</summary>
    private void PutDownEverythingHeldBy(string character)
    {
        var holder = $"character/{character}";
        if (CurrentScene(character) is not { } scene || !State.Holdings.TryGetValue(holder, out var items))
        {
            return;
        }

        foreach (var (item, count) in items.ToList())
        {
            State.Remove(holder, item, count);
            State.Add($"scene/{scene}", item, count);
        }

        Commit();
    }

    public void End(DateTimeOffset now)
    {
        RequireActive();
        Status = SessionStatus.Ended;
        EndedAt = now;
        Version++;
    }

    // ---- Playing ----

    /// <summary>A phone scanned the entry point of a Scene. Returns the ids of the Interactions that ran.</summary>
    public IReadOnlyList<string> OpenScene(Device device, string sceneId, DateTimeOffset now)
    {
        RequireActive();
        var character = RequireCharacter(device);
        if (Content.FindScene(sceneId) is null)
        {
            throw new DomainException("play.scene.unknown", "That scene is not part of this game.", kind: DomainErrorKind.NotFound);
        }

        switch (InspectScene(device, sceneId, now).Access)
        {
            case SceneAccess.NotReachable:
                throw new DomainException("play.scene.not-reachable", "You cannot get to that scene from where you are.", kind: DomainErrorKind.Conflict);
            case SceneAccess.Locked:
                throw new DomainException("play.scene.locked", "That way is locked for now.", kind: DomainErrorKind.Conflict);
        }

        return Apply(RulesEngine.Handle(Content.Rules, State, new SceneOpenedEvent(now, character, sceneId)), character, now);
    }

    /// <summary>
    /// Whether the Character of this phone may enter a Scene right now, and if not, why. A Scene with an enforced
    /// connection pointing at it can only be entered from a Scene that has a connection to it, and then only if that
    /// connection's unlock condition holds. The Scene the Character is already in, the game's start Scene for a
    /// Character that has not been anywhere, and Scenes with no enforced connection pointing at them are always open.
    /// The explanation is for the author; a phone is only told "locked", never the rule.
    /// </summary>
    public SceneAccessInspection InspectScene(Device device, string sceneId, DateTimeOffset now)
    {
        var character = RequireCharacter(device);
        var from = CurrentScene(character);
        var incoming = Content.ConnectionsTo(sceneId).ToList();
        if (from == sceneId || !incoming.Any(c => c.Enforced) || (from is null && sceneId == Content.StartSceneId))
        {
            return new SceneAccessInspection(SceneAccess.Open, null);
        }

        var via = incoming.Where(c => c.From == from).ToList();
        if (via.Count == 0)
        {
            return new SceneAccessInspection(
                SceneAccess.NotReachable,
                Explanation.Leaf(false, "connection", from is null ? "this scene can only be entered from another scene" : "no connection leads here from the current scene"));
        }

        var context = new EvaluationContext(Content.Rules, State, character, now);
        var explanations = via.Select(c => c.UnlockWhen is null ? null : ConditionEvaluator.Evaluate(c.UnlockWhen, context)).ToList();
        return explanations.Any(e => e is null or { Passed: true })
            ? new SceneAccessInspection(SceneAccess.Open, null)
            : new SceneAccessInspection(SceneAccess.Locked, explanations[0]);
    }

    /// <summary>Tries an answer on a puzzle block in the Character's current Scene.</summary>
    public AttemptOutcome Attempt(Device device, string blockId, JsonElement input, DateTimeOffset now)
    {
        RequireActive();
        var character = RequireCharacter(device);
        var block = FindVisibleBlock(character, blockId, now);

        var type = BlockTypes.Find(block.Type)!;
        if (!type.Interactive)
        {
            throw new DomainException("play.puzzle.not-interactive", "This block does not take attempts.");
        }

        var status = StatusOf(block.Id);
        if (status.Solved)
        {
            return new AttemptOutcome(AttemptStatus.Solved, "already-solved"); // idempotent: nothing fires twice
        }

        var result = type.Attempt(block.Config, input, status);
        Touch(now); // a wrong answer is still somebody playing

        if (result.NewState is { } roundState)
        {
            State.Values[$"puzzle/{block.Id}/state"] = roundState;
        }

        // What the rules get to hear about: a code typed into a code-word block (right or wrong, so a rule can answer a
        // particular wrong code), then the puzzle being solved.
        var events = new List<SessionEvent>();
        if (block.Type == CodeWordBlockType && input.ValueKind == JsonValueKind.String)
        {
            events.Add(new CodeEnteredEvent(now, character, block.Id, input.GetString()!));
        }

        var working = State.Clone();
        if (result.Status == AttemptStatus.Solved)
        {
            // Mark it solved first, so the rules it triggers can already see it as solved.
            working.Values[$"puzzle/{block.Id}/solved"] = JsonSerializer.SerializeToElement(true);
            events.Add(new PuzzleSolvedEvent(now, character, block.Id));
        }

        var handled = events.Count > 0 ? HandleAll(working, events) : null;
        if (result.Status == AttemptStatus.Solved || handled is { Outcomes.Count: > 0 })
        {
            // A wrong code that no rule listens for changes nothing, so the version stays put.
            Apply(handled!, character, now);
        }
        else if (result.NewState is not null)
        {
            Commit();
        }

        return new AttemptOutcome(result.Status, result.Feedback);
    }

    private const string CodeWordBlockType = "code-word";

    /// <summary>Runs the events one after the other, each seeing what the ones before it changed.</summary>
    private EvaluationResult HandleAll(SessionState from, IReadOnlyList<SessionEvent> events)
    {
        var state = from;
        var outcomes = new List<InteractionOutcome>();
        var reveals = new List<Reveal>();
        var warnings = new List<string>();
        foreach (var ev in events)
        {
            var step = RulesEngine.Handle(Content.Rules, state, ev);
            state = step.State;
            outcomes.AddRange(step.Outcomes);
            reveals.AddRange(step.Reveals);
            warnings.AddRange(step.Warnings);
        }

        return new EvaluationResult(state, outcomes, reveals, warnings);
    }

    /// <summary>Moves items from the floor of the Character's Scene into their inventory.</summary>
    public void Take(Device device, string item, int count = 1)
    {
        RequireActive();
        var character = RequireCharacter(device);
        var scene = CurrentScene(character) ?? throw Unavailable(item);
        Move(item, count, from: $"scene/{scene}", to: $"character/{character}");
    }

    /// <summary>Puts items from the Character's inventory onto the floor of their Scene.</summary>
    public void Drop(Device device, string item, int count = 1)
    {
        RequireActive();
        var character = RequireCharacter(device);
        var scene = CurrentScene(character) ?? throw Unavailable(item);
        Move(item, count, from: $"character/{character}", to: $"scene/{scene}");
    }

    /// <summary>Uses a carried item on a puzzle block or on the Scene the Character is in.</summary>
    public IReadOnlyList<string> UseItem(Device device, string item, UseTarget target, DateTimeOffset now)
    {
        RequireActive();
        var character = RequireCharacter(device);
        if (State.CountOf($"character/{character}", item) < 1)
        {
            throw Unavailable(item);
        }

        var scene = CurrentScene(character);
        var here = scene is not null && (target.Kind == UseTargetKind.Scene
            ? target.Id == scene
            : Content.FindScene(scene)!.Blocks.Flatten().Any(b => b.Id == target.Id));
        if (!here)
        {
            throw new DomainException("play.use.not-here", "That can only be used where you are.", kind: DomainErrorKind.Conflict);
        }

        return Apply(RulesEngine.Handle(Content.Rules, State, new ItemUsedEvent(now, character, item, target)), character, now);
    }

    // ---- What a phone sees ----

    public PlayerView View(Device device, DateTimeOffset now)
    {
        var character = device.CharacterId;

        // A phone with no role yet is shown the start Scene, so that is where it chooses a role (a character-picker block
        // there lists the roles it may take). It has not entered the Scene: that happens when it chooses.
        var scene = character is null ? Content.StartSceneId : CurrentScene(character);
        var context = new EvaluationContext(Content.Rules, State, character, now);

        var characters = Content.Characters.Select(c => new CharacterView(c.Id, c.Name)).ToList();
        // What a phone with no role may pick: the roles that do not start in a Scene.
        // A role that has moved to another Scene is not on offer: it has to come back to the start Scene first.
        var pickable = Content.PickableAtStart
            .Where(c => EffectiveScene(c.Id) == Content.StartSceneId)
            .Select(c => new CharacterView(c.Id, c.Name)).ToList();
        // Who this phone could swap to: the roles in the same Scene (the current one included), never the default role.
        // With no role yet, the roles it may pick.
        var switchable = character is null
            ? pickable
            : characters.Where(c => EffectiveScene(c.Id) == scene && (!Content.IsDefaultRole(c.Id) || c.Id == character)).ToList();
        var facts = new SessionFacts(
            characters.FirstOrDefault(c => c.Id == character),
            pickable,
            switchable,
            character is null ? [] : Stacks($"character/{character}"),
            scene is null ? [] : Stacks($"scene/{scene}"));

        SceneView? sceneView = null;
        if (scene is not null && Content.FindScene(scene) is { } playScene)
        {
            sceneView = new SceneView(scene, ViewBlocks(playScene.Blocks, context, facts));
        }

        return new PlayerView(
            Id, Status, Version, Content.Title, facts.Character, facts.Characters, sceneView, facts.Inventory, facts.SceneItems,
            Reveals.VisibleTo(character));
    }

    // ---- Internals ----

    /// <summary>The blocks this phone may see. A hidden container takes everything inside it along.</summary>
    private List<BlockView> ViewBlocks(IEnumerable<ContentBlock> blocks, EvaluationContext context, SessionFacts facts) =>
        blocks
            .Where(b => b.VisibleWhen is null || ConditionEvaluator.Evaluate(b.VisibleWhen, context).Passed)
            .Select(b =>
            {
                var type = BlockTypes.Find(b.Type)!;
                var status = StatusOf(b.Id);
                var children = b.Children.Count == 0
                    ? BlockView.NoChildren
                    : b.Children.ToDictionary(a => a.Key, a => (IReadOnlyList<BlockView>)ViewBlocks(a.Value, context, facts));
                return new BlockView(b.Id, b.Type, type.Interactive, status.Solved, type.View(b.Config, status, facts), children);
            })
            .ToList();

    private IReadOnlyList<ItemStack> Stacks(string holder) =>
        State.Holdings.TryGetValue(holder, out var items)
            ? items.OrderBy(i => i.Key, StringComparer.Ordinal).Select(i => StackOf(i.Key, i.Value)).ToList()
            : [];

    /// <summary>An item the Blueprint defines shows its name, description and icon; any other shows its id.</summary>
    private ItemStack StackOf(string item, int count)
    {
        var definition = Content.FindItem(item);
        return definition is null
            ? new ItemStack(item, count, item, null, null)
            : new ItemStack(item, count, definition.Name, definition.Description, definition.Icon is { } icon ? MediaReference.ToView(icon) : null);
    }

    private ContentBlock FindVisibleBlock(string character, string blockId, DateTimeOffset now)
    {
        var scene = CurrentScene(character);
        var context = new EvaluationContext(Content.Rules, State, character, now);
        var block = scene is null ? null : FindShown(Content.FindScene(scene)?.Blocks ?? [], blockId, context);

        // A block that is hidden from this Character, or sits inside a hidden container, is answered exactly like
        // one that is not here.
        return block
            ?? throw new DomainException("play.puzzle.not-here", "There is no such puzzle where you are.", kind: DomainErrorKind.Conflict);
    }

    /// <summary>Finds a block by id among the blocks that are shown, looking inside containers that are shown.</summary>
    private static ContentBlock? FindShown(IEnumerable<ContentBlock> blocks, string blockId, EvaluationContext context)
    {
        foreach (var block in blocks)
        {
            if (block.VisibleWhen is not null && !ConditionEvaluator.Evaluate(block.VisibleWhen, context).Passed)
            {
                continue;
            }

            if (block.Id == blockId)
            {
                return block;
            }

            foreach (var area in block.Children.Values)
            {
                if (FindShown(area, blockId, context) is { } found)
                {
                    return found;
                }
            }
        }

        return null;
    }

    private BlockStatus StatusOf(string blockId) =>
        new(
            State.Values.TryGetValue($"puzzle/{blockId}/solved", out var solved) && solved.ValueKind == JsonValueKind.True,
            State.Values.TryGetValue($"puzzle/{blockId}/state", out var state) ? state : null);

    private string? CurrentScene(string character) =>
        State.CharacterScenes.TryGetValue(character, out var scene) ? scene : null;

    /// <summary>
    /// Where a role is for the purpose of handing it over: the Scene it is in, or the start Scene while it has not been
    /// anywhere yet (the same rule that lets any role enter the start Scene freely). A role that starts in a Scene is
    /// placed from the beginning, so it is never "unplaced".
    /// </summary>
    private string? EffectiveScene(string character) => CurrentScene(character) ?? Content.StartSceneId;

    private string RequireCharacter(Device device) =>
        device.CharacterId
        ?? throw new DomainException("play.character.required", "Choose a character first.", kind: DomainErrorKind.Conflict);

    private void RequireActive()
    {
        if (Status != SessionStatus.Active)
        {
            throw new DomainException("play.session.ended", "This session has ended.", kind: DomainErrorKind.Conflict);
        }
    }

    private static DomainException Unavailable(string item) =>
        new("play.items.unavailable", $"'{item}' is not available.", kind: DomainErrorKind.Conflict);

    private void Move(string item, int count, string from, string to)
    {
        if (count < 1 || State.CountOf(from, item) < count)
        {
            throw Unavailable(item);
        }

        State.Remove(from, item, count);
        State.Add(to, item, count);
        Commit();
    }

    /// <summary>Takes over the engine's new state, records what it revealed, and saves the change.</summary>
    private IReadOnlyList<string> Apply(EvaluationResult result, string character, DateTimeOffset now)
    {
        _state = result.State;
        Touch(now);
        foreach (var reveal in result.Reveals)
        {
            // Whoever caused a reveal sees it, unless the rule names a Character.
            Reveals.Add(reveal, reveal.Character ?? character, now);
        }

        Commit();
        return result.Fired.ToList();
    }

    private void Commit()
    {
        StateJson = SessionStateJson.ToJson(State).ToJsonString();
        JournalJson = Reveals.ToJson();
        Version++;
    }

    private static SessionState ParseState(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return SessionStateJson.Parse(doc.RootElement);
    }
}
