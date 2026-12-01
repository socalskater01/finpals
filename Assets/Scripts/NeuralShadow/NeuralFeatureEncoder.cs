using System;
using System.Linq;
using UnityEngine;

namespace Finpals.NeuralShadow
{
    // Runtime projection of FINPALS-Features-1.1. No IDs/names enter the network.
    // Normalization is binary64 followed by one binary32 rounding (Phase 9B).
    public sealed class NeuralFeatureEncoder
    {
        public const int Count = 398;
        static readonly string[] Species = { "Unknown", "goldfish", "clownfish", "angelfish", "betta", "seahorse", "discus", "pufferfish", "pygmy", "lionfish", "seadragon", "gildfin" };
        static readonly string[] CapabilityNames = { "Explore", "Rest", "SeekFood", "Flee", "ApproachPlayer", "Socialize", "InspectLocation", "InspectObject", "Hide", "Play", "FollowFish", "AvoidFish", "UseSpeciesAbility", "Speak", "Inflate", "AnchorToPlant", "HideInAnemone", "Camouflage", "Burrow", "CleanOtherFish" };
        static readonly FishCapability[] Capabilities = CapabilityNames.Select(n => (FishCapability)Enum.Parse(typeof(FishCapability), n)).ToArray();
        float[] values; int offset;
        void Add(double v, bool signed = false)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) throw new ArgumentException("Nonfinite observation");
            float f = (float)Math.Max(signed ? -1.0 : 0.0, Math.Min(1.0, v));
            values[offset++] = f == 0 ? 0f : f;
        }
        void Bit(bool v) => Add(v ? 1 : 0);
        void Cat(int v, int n) { if (v < 0 || v >= n) throw new ArgumentException("Unknown contract enum"); for (int i = 0; i < n; i++) Bit(i == v); }
        void Empty(int n) { offset += n; }
        void Stat(float v) => Add((double)v / 10.0);
        static double Distance(float v) => (double)v / ((double)v + 10.0);
        void Metric(float? v, bool distance = true) { Bit(v.HasValue); Add(v.HasValue ? (distance ? Distance(v.Value) : v.Value) : 0); }
        void Point(Vector2? p, float? d)
        {
            bool present = p.HasValue && d.HasValue;
            Bit(present); Add(present ? (double)p.Value.x / 10000.0 : 0, true); Add(present ? (double)p.Value.y / 10000.0 : 0, true); Add(present ? Distance(d.Value) : 0);
        }
        void Relation(FishRelationship r)
        {
            Bit(r != null); Stat(r?.familiarity ?? 0); Stat(r?.affinity ?? 0); Stat(r?.rivalry ?? 0);
            Bit(r != null && (r.kind & FishRelationshipKind.Parent) != 0); Bit(r != null && (r.kind & FishRelationshipKind.BreedingPartner) != 0);
        }
        static int SpeciesIndex(string id) { int i = Array.IndexOf(Species, id); return i < 0 ? 0 : i; }
        public void Encode(FishObservation o, FishBrainContext c, float[] destination)
        {
            if (o == null || c == null || c.Observation != o || destination == null || destination.Length != Count) throw new ArgumentException("398-feature snapshot required");
            values = destination; offset = 0; Array.Clear(values, 0, Count);
            Stat(o.Hunger); Stat(o.Energy); Stat(o.Stress); Stat(o.Curiosity); Stat(o.Bold); Stat(o.Social); Stat(o.Trust);
            Cat(SpeciesIndex(o.Species),12); Cat((int)o.LifeStage,4); Cat((int)o.Zone,5); Cat((int)o.DayPhase,3); Cat((int)o.LastAction,6);
            Add((double)o.Position.x/10000.0,true); Add((double)o.Position.y/10000.0,true);
            Bit(o.IsScattering); Bit(o.IsCourting); Bit(o.IsOnPath); Bit(o.IsSleepy); Bit(o.IsResting); Bit(o.IsFeeding);
            Point(o.NearestFoodPosition,o.NearestFoodDistance);
            var p=o.Player;
            Bit(p?.Present ?? false); Bit(p?.Interacting ?? false); Bit(p?.CalmCall ?? false); Bit(p?.RecentlyStartled ?? false); Point(p?.Position,p?.Distance);
            Metric(o.ReefDistance); Metric(o.BubbleDistance); Metric(o.WallDistance);
            var condition=o.Conditions; Bit(condition != null); int pop=condition?.Population ?? 0; Add((double)pop/((double)pop+10.0));
            Metric(condition?.AlgaeCoverage,false); Metric(condition?.MaximumPlantHeight); Metric(condition?.NeglectStressActive.HasValue == true ? (float?)(condition.NeglectStressActive.Value ? 1 : 0) : null,false);
            Stat(c.HungerToEat); Stat(c.EnergyToRest); Stat(c.EnergyToWake);
            Cat((int)c.Restrictions.Lock,8); Cat((int)c.Restrictions.Owner,7); Bit(c.Restrictions.Interruptible); Cat((int)c.Restrictions.ContinuingAction,9);
            foreach(var capability in Capabilities) Bit((c.Capabilities & capability)!=0);
            Relation(c.NearbyRelationship);
            // Perception supplies distance/ordinal-ID ordering, bounded at 3/12.
            for(int i=0;i<3;i++)
            {
                if(i>=o.NearbyFish.Count){Empty(25);continue;}
                var f=o.NearbyFish[i]; Bit(true); Cat(SpeciesIndex(f.Species),12); Cat((int)f.Stage,4); Bit(f.Available); Add(Distance(f.Distance)); Relation(f.Relationship);
            }
            for(int i=0;i<12;i++)
            {
                if(i>=o.Objects.Count){Empty(13);continue;}
                var obj=o.Objects[i]; Bit(true); Cat((int)obj.Category,8); Bit(obj.Interactable); Add((double)obj.Position.x/10000.0,true); Add((double)obj.Position.y/10000.0,true); Add(Distance(obj.Distance));
            }
            var memories=c.ImportantMemories.OrderByDescending(m=>m.importance).ThenBy(m=>Math.Max(0,o.TimestampUnixMs-m.timestampUnixMs)).ThenBy(m=>m.memoryId,StringComparer.Ordinal).Take(3).ToArray();
            for(int i=0;i<3;i++)
            {
                if(i>=memories.Length){Empty(14);continue;}
                var m=memories[i]; Bit(true); Cat((int)m.type,6); Cat((int)m.valence,3); Cat((int)m.category,2); Add((double)m.importance/10.0);
                double seconds=(double)Math.Max(0,o.TimestampUnixMs-m.timestampUnixMs)/1000.0; Add(seconds/(seconds+120.0));
            }
            if(offset!=Count) throw new InvalidOperationException("Feature contract drift");
            values=null;
        }
    }
}
