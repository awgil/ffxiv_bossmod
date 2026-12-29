using BossMod.Data;

namespace BossMod;

// utility that recalculates ai hints based on different data sources (eg active bossmodule, etc)
// when there is no active bossmodule (eg in outdoor or on trash), we try to guess things based on world state (eg actor casts)
public sealed class AIHintsBuilder : IDisposable
{
    public const float RaidwideSize = 30;
    public const float MaxError = 2000f / 65535f; // TODO: this should really be handled by the rasterization itself...

    private readonly SmartRotationConfig _gazeConfig = Service.Config.Get<SmartRotationConfig>();
    private readonly AIHintsConfig _hintConfig = Service.Config.Get<AIHintsConfig>();

    public readonly Pathfinding.ObstacleMapManager Obstacles;
    private readonly Services.FloorGridService _floors;
    private readonly WorldState _ws;
    private readonly BossModuleManager _bmm;
    private readonly ZoneModuleManager _zmm;
    private readonly EventSubscriptions _subscriptions;
    private readonly Dictionary<ulong, (Actor Caster, Actor? Target, AOEShape Shape, bool IsCharge, bool IsLyingAboutTarget)> _activeAOEs = [];
    private readonly Dictionary<ulong, (Actor Caster, Actor? Target, AOEShape Shape)> _activeGazes = [];
    private ArenaBoundsCircle? _activeFateBounds;
    private bool AvoidGazes => _gazeConfig.Enabled2 && _gazeConfig.AvoidGazes;

    private float ConeFallback => Math.Clamp(_hintConfig.ConeFallbackAngle, 1, 180);

    // invincibility statuses
    // `f` refers to the Flags column, only specified if nonzero
    // `mod` refers to the ParamModifier column
    // `???` means the status appears to have no attributes that distinguish it from other buffs unrelated to invincibility (this is why the list is incomplete, the majority of these have no useful data)
    // invincibility can also be purely serverside, e.g. garuda normal
    public static readonly uint[] InvincibleStatuses =
    [
        151, // stoneskin f=12
        325, // invincibility ???
        328, // heart of the mountain ???
        385,
        394, // invincibility f=1
        469, // high and mighty ???
        529, // invincibility ???
        592, // ring of fire mod=100
        656,
        671,
        775,
        776,
        895,
        969,
        981,
        1240,
        1302,
        1303,
        1567,
        1570,
        1697,
        1829,
        1936,
        2413,
        2654,
        3012,
        3039,
        3052,
        3054,
        4410,
        4175
    ];

    // everything called "HP Recovery Down"
    public static readonly uint[] NoHealStatuses = [
        2852,
        2977,
        2978,
        3967,
    ];

    public AIHintsBuilder(WorldState ws, BossModuleManager bmm, ZoneModuleManager zmm, Pathfinding.ObstacleMapManager obstacles, Services.FloorGridService floors)
    {
        _ws = ws;
        _bmm = bmm;
        _zmm = zmm;
        Obstacles = obstacles;
        _floors = floors;
        _subscriptions = new
        (
            ws.Actors.CastStarted.Subscribe(OnCastStarted),
            ws.Actors.CastFinished.Subscribe(OnCastFinished),
            ws.Client.ActiveFateChanged.Subscribe(_ => _activeFateBounds = null)
        );
    }

    public void Dispose()
    {
        _subscriptions.Dispose();
    }

    public void Update(AIHints hints, int playerSlot, bool moveImminent)
    {
        var player = _ws.Party[playerSlot];

        hints.Clear();
        if (moveImminent || player?.PendingKnockbacks.Count > 0)
            hints.MaxCastTime = 0;
        if (player != null)
        {
            var playerAssignment = Service.Config.Get<PartyRolesConfig>()[_ws.Party.Members[playerSlot].ContentId];
            var activeModule = _bmm.DrawnModule?.StateMachine.ActivePhase != null ? _bmm.DrawnModule : null;
            var outOfCombatPriority = activeModule?.ShouldPrioritizeAllEnemies == true ? 0 : AIHints.Enemy.PriorityUndesirable;
            FillEnemies(hints, playerAssignment == PartyRolesConfig.Assignment.MT || playerAssignment == PartyRolesConfig.Assignment.OT && !_ws.Party.WithoutSlot().Any(p => p != player && p.Role == Role.Tank), outOfCombatPriority);
            if (activeModule != null)
            {
                if (activeModule.Components.Count == 0)
                    CalculateAutoHints(hints, player, false);
                activeModule.CalculateAIHints(playerSlot, player, playerAssignment, hints, Obstacles, _floors);
            }
            else
            {
                CalculateAutoHints(hints, player, true);
                _zmm.ActiveModule?.CalculateAIHints(playerSlot, player, hints);
            }
        }
        hints.Normalize();
    }

    // fill list of potential targets from world state
    private void FillEnemies(AIHints hints, bool playerIsDefaultTank, int priorityPassive = AIHints.Enemy.PriorityUndesirable)
    {
        var allowedFateID = Utils.IsPlayerSyncedToFate(_ws) ? _ws.Client.ActiveFate.ID : 0;
        foreach (var actor in _ws.Actors.Where(a => IsTargetable(a) && !a.IsAlly && !a.IsDead))
        {
            var index = actor.CharacterSpawnIndex;
            if (index < 0 || index >= hints.Enemies.Length)
                continue;

            // determine default priority for the enemy
            var (priority, reason) = actor.FateID > 0 && actor.FateID != allowedFateID ? (AIHints.Enemy.PriorityInvincible, $"fate {actor.FateID} != {allowedFateID}") // fate mob in fate we are NOT a part of can't be damaged at all
                : actor.Visibility == Visibility.Blocked ? (AIHints.Enemy.PriorityInvincible, "los failed") // blocked by terrain
                : actor.PendingDead ? (AIHints.Enemy.PriorityPointless, "dying") // this mob is about to be dead, any attacks will likely ghost
                : actor.AggroPlayer ? (0, "aggro table") // enemies in our enmity list can be attacked, regardless of who they are targeting (since they are keeping us in combat)
                : actor.InCombat && _ws.Party.FindSlot(actor.TargetID) >= 0 ? (0, "attacking party") // we generally want to assist our party members (note that it includes allied npcs in duties)
                : (priorityPassive, "passive"); // this enemy is either not pulled yet or fighting someone we don't care about - try not to aggro it by default

            var enemy = hints.Enemies[index] = new(actor, priority, playerIsDefaultTank, reason);

            // maybe unnecessary?
            if (actor.FateID > 0 && actor.FateID == allowedFateID && !Utils.IsBossFate(actor.FateID))
                enemy.ForbidDOTs = true;

            if (actor.Type == ActorType.Part)
                enemy.CanMove = false;

            if (EnemyBehavior.TryGet(actor.OID, out var beh))
            {
                enemy.TankDistance = beh.TankDistance;
                enemy.CanMove = beh.CanMove;
            }

            hints.PotentialTargets.Add(enemy);
        }
    }

    private bool IsTargetable(Actor a) => a.IsTargetable; //|| a.Statuses.Any(s => s.ID is 676 or 1621 or 3997);

    private void CalculateAutoHints(AIHints hints, Actor player, bool setBounds)
    {
        if (setBounds)
        {
            var inFate = Utils.IsPlayerSyncedToFate(_ws);
            var center = inFate ? _ws.Client.ActiveFate.Center : player.PosRot.XYZ();
            var (e, bitmap) = _floors.Enabled ? default : Obstacles.Find(center);
            var resolution = bitmap?.PixelSize ?? 0.5f;
            if (inFate)
            {
                hints.PathfindMapCenter = new(_ws.Client.ActiveFate.Center.XZ());
                hints.PathfindMapBounds = (_activeFateBounds ??= new ArenaBoundsCircle(_ws.Client.ActiveFate.Radius, resolution));
                if (e != null && bitmap != null)
                {
                    var originCell = (hints.PathfindMapCenter - e.Origin) / resolution;
                    var originX = (int)originCell.X;
                    var originZ = (int)originCell.Z;
                    var halfSize = (int)(_ws.Client.ActiveFate.Radius / resolution);
                    hints.PathfindMapObstacles = new(bitmap, new(originX - halfSize, originZ - halfSize, originX + halfSize, originZ + halfSize));
                }
            }
            else if (e != null && bitmap != null)
            {
                var originCell = (player.Position - e.Origin) / resolution;
                var originX = (int)originCell.X;
                var originZ = (int)originCell.Z;
                // if player is too close to the border, adjust origin
                originX = Math.Min(originX, bitmap.Width - e.ViewWidth);
                originZ = Math.Min(originZ, bitmap.Height - e.ViewHeight);
                originX = Math.Max(originX, e.ViewWidth);
                originZ = Math.Max(originZ, e.ViewHeight);
                // TODO: consider quantizing even more, to reduce jittering when player moves?..
                hints.PathfindMapCenter = e.Origin + resolution * new WDir(originX, originZ);
                hints.PathfindMapBounds = new ArenaBoundsRect(e.ViewWidth * resolution, e.ViewHeight * resolution, MapResolution: resolution); // note: we don't bother caching these bounds, they are very lightweight
                hints.PathfindMapObstacles = new(bitmap, new(originX - e.ViewWidth, originZ - e.ViewHeight, originX + e.ViewWidth, originZ + e.ViewHeight));
            }
            else
            {
                hints.PathfindMapCenter = player.Position.Rounded(5);
                // try to keep player near grid center
                var playerOffset = player.Position - hints.PathfindMapCenter;
                if (playerOffset.X < -1.25f)
                    hints.PathfindMapCenter.X -= 2.5f;
                else if (playerOffset.X > 1.25f)
                    hints.PathfindMapCenter.X += 2.5f;
                if (playerOffset.Z < -1.25f)
                    hints.PathfindMapCenter.Z -= 2.5f;
                else if (playerOffset.Z > 1.25f)
                    hints.PathfindMapCenter.Z += 2.5f;
                // keep default bounds
            }
            _floors.Apply(_ws, player, hints);
        }

        foreach (var aoe in _activeAOEs.Values)
        {
            if (aoe.Caster.IsAlly)
                continue;

            if (aoe.Caster.CastInfo?.TargetID == player.InstanceID && !aoe.IsLyingAboutTarget)
                continue;

            var targetPos = aoe.Caster.CastInfo!.LocXZ;
            if (!aoe.IsLyingAboutTarget && aoe.Target is { } tar && tar != aoe.Caster)
                targetPos = tar.Position;
            var rot = aoe.Caster.CastInfo!.Rotation;
            var finishAt = _ws.FutureTime(aoe.Caster.CastInfo.RemainingTime);

            var f = aoe.IsCharge
                ? ShapeDistance.Rect(aoe.Caster.Position, targetPos, ((AOEShapeRect)aoe.Shape).HalfWidth)
                : aoe.Shape.Distance(targetPos, rot);

            hints.AddForbiddenZone(p => f.Call(p) - MaxError, finishAt, aoe.Caster.InstanceID);
        }

        foreach (var gaze in _activeGazes.Values)
        {
            var target = gaze.Target?.Position ?? gaze.Caster.CastInfo!.LocXZ;
            var rot = gaze.Caster.CastInfo!.Rotation;
            var finishAt = _ws.FutureTime(gaze.Caster.CastInfo.RemainingTime);
            if (gaze.Shape.Check(player.Position, target, rot))
                hints.ForbiddenDirections.Add((Angle.FromDirection(target - player.Position), 45.Degrees(), finishAt));
        }

        foreach (var (slot, ally) in _ws.Party.WithSlot())
        {
            if (ally.IsDead || !ally.IsTargetable)
                continue;

            var dispel = ally.PendingDispels.Count > 0;
            var bene = ally.PendingHPRaw >= ally.HPMP.MaxHP;

            foreach (var s in ally.Statuses)
            {
                if (!dispel && Utils.StatusIsRemovable(s.ID))
                    hints.SetCleanseDeadline(slot, s.ExpireAt);

                if (NoHealStatuses.Contains(s.ID))
                    hints.SetNoHealDuration(slot, s.ExpireAt);

                if (!bene && s.ID == 1769)
                    hints.SetDoomDeadline(slot, s.ExpireAt);
            }
        }
    }

    private bool IsValidEnemy(Actor actor) => actor is { Type: ActorType.Enemy or ActorType.Helper, IsAlly: false };

    private void OnCastStarted(Actor actor)
    {
        if (!IsValidEnemy(actor))
            return;

        if (Service.LuminaRow<Lumina.Excel.Sheets.Action>(actor.CastInfo!.Action.ID) is not { } data)
            return;

        if (_hintConfig.OmenSetting == AIHintsConfig.OmenBehavior.OmenOnly && data.Omen.RowId == 0)
            return;

        // gaze
        if (data.VFX.RowId == 25 && AvoidGazes)
        {
            if (GuessShape(data, actor) is AOEShape sh)
                _activeGazes[actor.InstanceID] = (actor, _ws.Actors.Find(actor.CastInfo.TargetID), sh);
            return;
        }

        if (!actor.CastInfo!.IsSpell() || data.CastType == 1)
            return;
        //if (data.Omen.Row == 0)
        //    return; // to consider: ignore aoes without omen, such aoes typically need a module to resolve...

        if (_hintConfig.OmenSetting != AIHintsConfig.OmenBehavior.AutomaticConservative && data.CastType is 2 or 5 && data.EffectRange >= RaidwideSize)
            return;
        if (GuessShape(data, actor) is not AOEShape shape)
        {
            Service.Log($"[AutoHints] Unknown cast type {data.CastType} for {actor.CastInfo.Action}");
            return;
        }
        var target = _ws.Actors.Find(actor.CastInfo.TargetID);
        _activeAOEs[actor.InstanceID] = (actor, target, shape, data.CastType == 8, data.RowId == 12218);
    }

    private void OnCastFinished(Actor actor)
    {
        _activeAOEs.Remove(actor.InstanceID);
        _activeGazes.Remove(actor.InstanceID);
    }

    private AOEShape? GuessShape(Lumina.Excel.Sheets.Action data, Actor actor)
    {
        switch (data.CastType)
        {
            case 2:
                return new AOEShapeCircle(data.EffectRange); // used for some point-blank aoes and enemy location-targeted - does not add caster hitbox
            case 3:
                return new AOEShapeCone(data.EffectRange + actor.HitboxRadius, DetermineConeAngle(data) * 0.5f);
            case 4:
                return new AOEShapeRect(data.EffectRange + actor.HitboxRadius, data.XAxisModifier * 0.5f);
            case 5:
                return new AOEShapeCircle(data.EffectRange + actor.HitboxRadius);
            case 8:
                return new AOEShapeRect(1, data.XAxisModifier * 0.5f);
            case 10:
                var inner = DetermineDonutInner(data);
                if (inner == 0 && _hintConfig.DonutFallback == AIHintsConfig.DonutFallbackBehavior.Ignore)
                    return null;
                return new AOEShapeDonut(MathF.Max(0, inner), data.EffectRange);
            case 11:
                return new AOEShapeCross(data.EffectRange, data.XAxisModifier * 0.5f);
            case 12:
                return new AOEShapeRect(data.EffectRange, data.XAxisModifier * 0.5f);
            case 13:
                return new AOEShapeCone(data.EffectRange, DetermineConeAngle(data) * 0.5f);

            case 6: // ???
            case 7: // new AOEShapeCircle(data.EffectRange), used for player ground-targeted circles like asylum
            default:
                return null;
        }
    }

    private Angle DetermineConeAngle(Lumina.Excel.Sheets.Action data)
    {
        if (data.Omen.ValueNullable is not { } omen || omen.RowId == 0)
        {
            Service.Log($"[AutoHints] No omen data for {data.RowId} '{data.Name}'...");
            return ConeFallback.Degrees();
        }
        var path = omen.Path.ToString();
        var pos = path.IndexOf("fan", StringComparison.Ordinal);
        if (pos < 0 || pos + 6 > path.Length || !int.TryParse(path.AsSpan(pos + 3, 3), out var angle))
        {
            Service.Log($"[AutoHints] Can't determine angle from omen ({path}/{omen.PathAlly}) for {data.RowId} '{data.Name}'...");
            return ConeFallback.Degrees();
        }
        return angle.Degrees();
    }

    private static float DetermineDonutInner(Lumina.Excel.Sheets.Action data)
    {
        if (Utils.GuessDonutInner(data, out var radius))
        {
            if (radius != null)
                return radius.Value;
            else
            {
                Service.Log($"[AutoHints] Can't determine inner radius from omen ({data.Omen.Value.Path}/{data.Omen.Value.PathAlly}) for {data.RowId} '{data.Name}'...");
                return 0;
            }
        }

        Service.Log($"[AutoHints] No omen data for {data.RowId} '{data.Name}'...");
        return 0;
    }
}
