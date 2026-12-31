namespace BossMod.Endwalker.Criterion.C01ASS.C012Gladiator;

class SunderedRemains(BossModule module, AID aid) : Components.StandardAOEs(module, aid, new AOEShapeCircle(10)); // TODO: max-casts...
class NSunderedRemains(BossModule module) : SunderedRemains(module, AID.NSunderedRemains);
class SSunderedRemains(BossModule module) : SunderedRemains(module, AID.SSunderedRemains);

class ChainsOfResentment(BossModule module) : Components.Chains(module, (uint)TetherID.ChainsOfResentment, chainLength: 28);

class ScreamOfTheFallen(BossModule module) : Components.UniformStackSpread(module, 0, 15, alwaysShowSpreads: true)
{
    public int NumCasts { get; private set; }
    private BitMask _second;
    private readonly List<Actor> _towers = [];

    private const float _towerRadius = 3;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (!IsSpreadTarget(actor))
            hints.Add("Soak the tower!", !ActiveTowers(_second[slot]).Any(t => t.Position.InCircle(actor.Position, _towerRadius)));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        var firstWave = NumCasts < 2;
        var towers = ActiveTowers(firstWave).ToList();
        if (towers.Count == 0 || NumCasts >= 4)
            return;

        if (IsSpreadTarget(actor))
        {
            var activation = Spreads.First(s => s.Target == actor).Activation;
            foreach (var t in towers)
                hints.AddForbiddenZone(ShapeDistance.Circle(t.Position, SpreadRadius + 2), activation);
        }
        else
        {
            var tower = towers.MinBy(t => (t.Position - actor.Position).LengthSq())!;
            var other = Raid.WithoutSlot().FirstOrDefault(p => p != actor && !IsSpreadTarget(p));
            if (towers.Count == 2 && other != null)
            {
                float cost(Actor mine, Actor theirs) => (mine.Position - actor.Position).Length() + (theirs.Position - other.Position).Length();
                tower = cost(towers[0], towers[1]) <= cost(towers[1], towers[0]) ? towers[0] : towers[1];
            }
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(tower.Position, _towerRadius - 1), Module.CastFinishAt(tower.CastInfo));
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (!IsSpreadTarget(pc))
            foreach (var t in ActiveTowers(_second[pcSlot]))
                Arena.AddCircle(t.Position, _towerRadius, ArenaColor.Safe, 2);
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        switch ((SID)status.ID)
        {
            case SID.FirstInLine:
                AddSpread(actor, SpreadActivation(actor));
                break;
            case SID.SecondInLine:
                _second.Set(Raid.FindSlot(actor.InstanceID));
                break;
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID is AID.NExplosion or AID.SExplosion)
            _towers.Add(caster);
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID is AID.NExplosion or AID.SExplosion)
        {
            switch (++NumCasts)
            {
                case 2:
                    Spreads.Clear();
                    foreach (var p in Raid.WithSlot().IncludedInMask(_second).Actors())
                        AddSpread(p, SpreadActivation(p));
                    break;
                case 4:
                    Spreads.Clear();
                    break;
            }
        }
    }

    private DateTime SpreadActivation(Actor actor) => actor.FindStatus(SID.ScreamOfTheFallen)?.ExpireAt ?? default;

    private IEnumerable<Actor> ActiveTowers(bool second) => second ? _towers.Take(2) : _towers.Skip(2);
}
