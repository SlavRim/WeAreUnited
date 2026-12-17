using RimWorld.Planet;
using Verse.AI.Group;

namespace WeAreUnited;

public partial class JobDriver_AskToUnite : JobDriver
{
    public UniteComp_Properties Properties => Actor.def.GetCompProperties<UniteComp_Properties>();
    
    public Pawn Actor => pawn;
    private Pawn? target;
    public Pawn Target => target ??= job.GetTarget(TargetIdx).Pawn;

    public static int WaitTicks = 5f.SecondsToTicks();
    
    public static readonly TargetIndex TargetIdx = TargetIndex.A;
    
    public override bool TryMakePreToilReservations(bool errorOnFailed) => 
        Actor.Reserve(Target, job);
    
    public override IEnumerable<Toil> MakeNewToils()
    {
        // e.g. the target boarded a shuttle before we reached them.
        this.FailOnDespawnedOrNull(TargetIdx);

        yield return Toils_Interpersonal.GotoInteractablePosition(TargetIdx);

        var toil = Toils_General.Wait(WaitTicks, TargetIdx)
            .WithProgressBarToilDelay(TargetIdx, WaitTicks);
        toil.AddPreInitAction(ForceTargetToWait);
        toil.AddPreTickAction(KeepTargetWaiting);
        
        yield return toil;
        
        yield return Toils_General.Do(TryRecruit);
        
        yield return Toils_Interpersonal.SetLastInteractTime(TargetIdx);
        
        yield return Toils_General.Do(End);
    }
    
    public virtual void TryRecruit()
    {   
        var chance = Factor;
        if (!Rand.Chance(chance))
        {
            NotifyFailed(chance);
            return;
        }

        Recruit();
        NotifySucceeded(chance);
    }

    public virtual void Recruit()
    {
        var target = Target;
        if (target.GetCaravan() is { } caravan)
        {
            target.GetLord()?.Notify_PawnLost(target, PawnLostCondition.LeftVoluntarily);
            caravan.RemovePawn(target);
        }

        if (target.roping is { } rope)
        {
            rope.DropRopes();
        }
        
        var shuttles = GetShuttlesRequiring(target);
        
        InteractionWorker_RecruitAttempt.DoRecruit(Actor, target);

        // Pawns like bestowing ceremony guards are required passengers of their faction's shuttle,
        // which would otherwise wait forever for a pawn that is now our colonist.
        foreach (var shuttle in shuttles) 
            shuttle.requiredPawns.Remove(target);
    }

    public static List<CompShuttle> GetShuttlesRequiring(Pawn pawn)
    {
        List<CompShuttle> result = [];
        if (pawn.MapHeld is not { } map)
            return result;

        foreach (var thing in map.listerThings.ThingsInGroup(ThingRequestGroup.Transporter))
        {
            if (thing.TryGetComp<CompShuttle>() is { requiredPawns: { } required } shuttle && required.Contains(pawn))
                result.Add(shuttle);
        }

        return result;
    }

    public virtual void ForceTargetToWait() => ForceTargetToWait(WaitTicks);

    public virtual void ForceTargetToWait(int ticks) => PawnUtility.ForceWait(Target, ticks, Actor);

    /// Something else (e.g. a lord switching duties after another party member got recruited) 
    /// may interrupt the target's forced wait, so the target would walk away mid-conversation.
    public virtual void KeepTargetWaiting()
    {
        var target = Target;
        if (target is not { Spawned: true, jobs: not null } || target.Downed || target.InMentalState)
            return;

        if (target.CurJob?.GetTarget(TargetIndex.A).Thing == Actor)
            return;

        ForceTargetToWait(Math.Max(ticksLeftThisToil, 1));
    }

    public virtual void End() => EndJobWith(JobCondition.Succeeded);
}