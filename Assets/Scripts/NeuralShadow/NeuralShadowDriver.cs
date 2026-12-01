using System;
using System.Collections.Generic;
using UnityEngine;

namespace Finpals.NeuralShadow
{
    // Companion to the frozen FishBrainAgent: consumes its accepted, detached request
    // once, after its LateUpdate. No new decision requests or controller writes.
    [DefaultExecutionOrder(32000)]
    public sealed class NeuralShadowDriver : MonoBehaviour
    {
        static NeuralShadowDriver instance;
        readonly Dictionary<FishBrainAgent,Guid> observed=new Dictionary<FishBrainAgent,Guid>();
        readonly List<FishBrainAgent> stale=new List<FishBrainAgent>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics(){instance=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            // Reuse safely even when both domain and scene reload are disabled.
            var existing=FindObjectsByType<NeuralShadowDriver>(FindObjectsInactive.Include,FindObjectsSortMode.InstanceID);
            foreach(var driver in existing)
            {
                if(instance==null){instance=driver;driver.observed.Clear();driver.stale.Clear();driver.gameObject.SetActive(true);driver.enabled=true;}
                else Destroy(driver.gameObject);
            }
            if(instance==null)instance=new GameObject("FINPALS neural shadow observer").AddComponent<NeuralShadowDriver>();
            DontDestroyOnLoad(instance.gameObject);
        }
        void LateUpdate(){Poll();}
        public void Poll()
        {
            foreach(var fish in FishController.All)
            {
                if(fish==null)continue;
                var agent=fish.GetComponent<FishBrainAgent>();
                if(agent==null||!agent.isActiveAndEnabled||agent.EffectiveMode!=FishBrainMode.Shadow)continue;
                var proposal=agent.LatestProposal;var context=agent.LastContext;var observation=agent.LastObservation;
                if(proposal==null||context==null||observation==null||proposal.RequestId!=context.RequestId||!observation.IsPersistent)continue;
                if(observed.TryGetValue(agent,out var request)&&request==proposal.RequestId)continue;
                observed[agent]=proposal.RequestId;
                NeuralLivePilot.ObserveFood(fish,observation,context.Sequence);
                FishNeuralShadow.Observe(observation,context,proposal);
            }
            stale.Clear();foreach(var item in observed)if(item.Key==null||!item.Key.isActiveAndEnabled)stale.Add(item.Key);
            foreach(var key in stale)observed.Remove(key);
        }
        void OnDestroy(){observed.Clear();stale.Clear();if(instance==this){instance=null;FishNeuralShadow.Shutdown();}}
    }
}
