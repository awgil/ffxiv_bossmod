namespace BossMod.Shadowbringers.Ultimate.TEA;

class P3Inception1(BossModule module) : Components.CastCounter(module, AID.JudgmentCrystalAOE)
{
    private readonly List<Actor> _plasmaspheres = [];
    private readonly Actor?[] _tetherSources = new Actor?[PartyState.MaxPartySize];
    private readonly WPos[] _assignedPositions = new WPos[PartyState.MaxPartySize];
    private readonly WPos[] _adHocCrystalPositions = new WPos[PartyState.MaxPartySize];

    public bool AllSpheresSpawned => _plasmaspheres.Count == 4;
    public bool CrystalsDone => NumCasts > 0;

    private const float _crystalRadius = 5;
    private const float _sphereRadius = 6;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (!AllSpheresSpawned)
            return;

        var sphere = _tetherSources[slot];
        if (sphere != null)
        {
            if (!sphere.IsDead && Raid.WithSlot(true).WhereSlot(s => _tetherSources[s] != null).InRadiusExcluding(actor, _sphereRadius * 2).Any())
                hints.Add("GTFO from other tethers!");
        }
        else if (!CrystalsDone)
        {
            if (Raid.WithSlot(true).WhereSlot(s => _tetherSources[s] == null).InRadiusExcluding(actor, _crystalRadius * 2).Any())
                hints.Add("GTFO from other crystals!");
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_tetherSources[slot] is { IsDead: false })
            hints.AddDestinationForced(_assignedPositions[slot], actor.Position);

        if (_adHocCrystalPositions[slot] != default)
        {
            if (!CrystalsDone)
                hints.AddDestinationForced(_adHocCrystalPositions[slot], actor.Position);

            foreach (var (pSlot, pActor) in Raid.WithSlot(true).WhereSlot(s => _tetherSources[s] is { IsDead: false }))
                hints.AddForbiddenZone(ShapeDistance.Circle(pActor.Position, _sphereRadius), DateTime.MaxValue);
        }

        if (hints.FindEnemy(((TEA)Module).TrueHeart()) is { } heart)
        {
            heart.ForbidDOTs = true;
            // hitting heart advances combo
            heart.ShouldBeTargeted = true;
            heart.Priority = -1;
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (!AllSpheresSpawned)
            return;

        foreach (var (slot, player) in Raid.WithSlot(true))
        {
            var sphere = _tetherSources[slot];
            if (sphere != null)
            {
                if (!sphere.IsDead)
                {
                    Arena.Actor(sphere, ArenaColor.Object, true);
                    Arena.AddLine(sphere.Position, player.Position, slot == pcSlot ? ArenaColor.Safe : ArenaColor.Danger);
                    Arena.AddCircle(player.Position, _sphereRadius, ArenaColor.Danger);
                }
            }
            else if (!CrystalsDone)
            {
                Arena.AddCircle(player.Position, _crystalRadius, ArenaColor.Danger);
            }
        }

        var pcSphere = _tetherSources[pcSlot];
        if (pcSphere != null)
        {
            if (!pcSphere.IsDead)
            {
                Arena.AddCircle(_assignedPositions[pcSlot], 0.75f, ArenaColor.Safe);
            }
        }
        else if (!CrystalsDone)
        {
            Arena.AddCircle(_assignedPositions[pcSlot] + new WDir(-5, -5), 0.75f, ArenaColor.Safe);
            Arena.AddCircle(_assignedPositions[pcSlot] + new WDir(-5, +5), 0.75f, ArenaColor.Safe);
            Arena.AddCircle(_assignedPositions[pcSlot] + new WDir(+5, -5), 0.75f, ArenaColor.Safe);
            Arena.AddCircle(_assignedPositions[pcSlot] + new WDir(+5, +5), 0.75f, ArenaColor.Safe);
        }
    }

    public override void OnTethered(Actor source, ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Plasmasphere && (OID)source.OID == OID.Plasmasphere)
        {
            _plasmaspheres.Add(source);
            if (Raid.TryFindSlot(tether.Target, out var slot))
                _tetherSources[slot] = source;

            if (AllSpheresSpawned)
                InitAssignments();
        }
    }

    private void InitAssignments()
    {
        // alex is either at N or S cardinal; 2 spheres are E and 2 spheres are W
        // for tethered player, assign 45-degree spot on alex's side, as far away from source as possible
        var alexNorth = ((TEA)Module).AlexPrime()?.Position.Z < Module.Center.Z;
        var boxPos = Module.Center + new WDir(0, alexNorth ? 13 : -13);

        for (var slot = 0; slot < _tetherSources.Length; ++slot)
        {
            var sphere = _tetherSources[slot];
            if (sphere != null)
            {
                var sphereWest = sphere.Position.X < Module.Center.X;
                var sameSideSphere = _plasmaspheres.Find(o => o != sphere && (o.Position.X < Module.Center.X) == sphereWest);
                var sphereNorth = sphere.Position.Z < sameSideSphere?.Position.Z;

                var spotDir = alexNorth ? (sphereNorth ? 90.Degrees() : 135.Degrees()) : (sphereNorth ? 45.Degrees() : 90.Degrees());
                if (!sphereWest)
                    spotDir = -spotDir;
                _assignedPositions[slot] = Module.Center + 18 * spotDir.ToDirection();
            }
            else
            {
                // TODO: consider assigning concrete spots...
                _assignedPositions[slot] = boxPos;
            }
        }

        foreach (var ((slot, _), offset) in Raid.WithSlot().WhereSlot(slot => _tetherSources[slot] == null).OrderBy(a => a.Item2.InstanceID).Zip(CurveApprox.Rect(new(5.2f, 0), new(0, 5.2f))))
            _adHocCrystalPositions[slot] = boxPos + offset;
    }
}

class P3Tetrashatter(BossModule module) : Components.GenericAOEs(module)
{
    readonly List<AOEInstance> _sources = [];
    const float _falloffRadius = 20;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _sources;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.JudgmentCrystalAOE)
        {
            _sources.Add(new(new AOEShapeCircle(_falloffRadius), spell.TargetXZ, default, WorldState.FutureTime(5.8f)));
            if (_sources.Count == 4)
            {
                _sources.SortBy(s => (s.Origin - Arena.Center).LengthSq());
                _sources.Ref(0).Activation = _sources.Ref(1).Activation = WorldState.FutureTime(6.7f);
            }
        }

        if ((AID)spell.Action.ID is AID.Tetrashatter or AID.TetrashatterFail)
            _sources.RemoveAll(c => c.Origin.AlmostEqual(caster.Position, 1));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        foreach (var s in _sources)
            hints.AddPredictedDamage(new(0xFF), s.Activation);
    }
}
