namespace BossMod.Shadowbringers.Ultimate.TEA;

class P3Inception4Cleaves(BossModule module) : Components.GenericBaitAway(module, AID.AlphaSwordP3)
{
    private static readonly AOEShapeCone _shape = new(30, 45.Degrees()); // TODO: verify angle

    public override void Update()
    {
        CurrentBaits.Clear();
        var source = ((TEA)Module).CruiseChaser();
        if (source != null)
            CurrentBaits.AddRange(Raid.WithoutSlot().SortedByRange(source.Position).Take(3).Select(t => new Bait(source, t, _shape)));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { }
}

class P3Inception4Hints(BossModule module) : BossComponent(module)
{
    private List<WPos>[]? _safespots;
    private readonly PartyRolesConfig.Assignment[] _assignments = Service.Config.Get<PartyRolesConfig>().AssignmentsPerSlot(module.Raid);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.SacramentInception)
            Init();
    }

    private void Init()
    {
        _safespots = new List<WPos>[8];

        var jumpSrc = Module.Enemies(OID.BruteJustice).FirstOrDefault();
        if (jumpSrc == null)
        {
            ReportError($"Brute Justice not found while initializing Inception hints, wtf?");
            for (var i = 0; i < _safespots.Length; i++)
                _safespots[i] = [];
            return;
        }

        var bjDir = Angle.FromDirection(jumpSrc.Position - Arena.Center).ToDirection();

        var jumpBait = Service.Config.Get<TEAConfig>().P3InceptionSuperjump;

        foreach (var (slot, actor) in Raid.WithSlot())
        {
            _safespots[slot] = [];

            // phys vuln, player can't bait alpha sword
            if (actor.FindStatus(SID.PhysicalVulnerabilityUp, DateTime.MaxValue) != null)
            {

                if (actor.Role == Role.Tank && (_assignments.Length == 0 || _assignments[slot] == jumpBait))
                {
                    // configured tank go far
                    _safespots[slot].Add(Arena.Center - bjDir * 18.5f);
                }
                else
                {
                    // dps, other tank: wait on far side of CC
                    _safespots[slot].Add(Arena.Center - bjDir * 7);
                }
            }
            else if (actor.Role == Role.Healer)
            {
                // healers bait alpha north/south (TODO: add config option to define healer prio)
                _safespots[slot].Add(Arena.Center + bjDir.OrthoR() * 2.5f);
                _safespots[slot].Add(Arena.Center + bjDir.OrthoL() * 2.5f);
            }
            else
            {
                // remaining dps bait await from party
                _safespots[slot].Add(Arena.Center + bjDir * 2.5f);
            }
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var spot in _safespots?.BoundSafeAt(pcSlot) ?? [])
            Arena.AddCircle(spot, 1, ArenaColor.Safe);
    }

    public override void AddMovementHints(int slot, Actor actor, MovementHints movementHints)
    {
        foreach (var spot in _safespots?.BoundSafeAt(slot) ?? [])
            movementHints.Add((actor.Position, spot, ArenaColor.Safe));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_safespots?.BoundSafeAt(slot) is [var spot])
            hints.AddDestinationForced(spot, actor.Position);

        if (_safespots?.BoundSafeAt(slot) is [var spotN, var spotS])
            hints.AddDestinationForced(assignment == PartyRolesConfig.Assignment.H1 ? spotN : spotS, actor.Position);
    }
}
