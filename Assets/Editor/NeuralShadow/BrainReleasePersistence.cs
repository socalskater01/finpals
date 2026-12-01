using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;
using UnityEngine;

// Synchronous isolated save round-trip using the real serializer and scene spawner.
// Never permits a fixture save to survive the call, including exceptions.
public static class BrainReleasePersistence
{
    public static void Verify(List<FishController> fish)
    {
        string original=PlayerPrefs.GetString("pf_tank_v1","");bool existed=PlayerPrefs.HasKey("pf_tank_v1");
        var pair=GameData.StartingPair.ToArray();int checks=0;GameObject spawner=null;
        Action<bool,string> check=(ok,label)=>{checks++;if(!ok)throw new Exception("Release persistence: "+label);};
        try
        {
            check(fish.Count==11,"11 original fish");
            var ids=fish.Select(f=>f.GetComponent<FishIdentity>().Id).ToArray();
            check(ids.Distinct().Count()==11,"unique stable identities");
            fish[0].State.fishName="Release rename verification";
            check(fish[0].GetComponent<FishIdentity>().Id==ids[0],"rename keeps identity");
            var expected=fish.Select(TankSave.Capture).ToArray();
            TankSave.Save();var loaded=TankSave.Load();
            check(loaded.schemaVersion==TankSave.CurrentSchemaVersion&&loaded.fish.Count==11,"actual Save/Load schema and count");
            for(int i=0;i<11;i++)check(JsonUtility.ToJson(expected[i])==JsonUtility.ToJson(loaded.fish[i]),"all fish fields and experiences round-trip");
            foreach(var f in fish)UnityEngine.Object.DestroyImmediate(f.gameObject);fish.Clear();
            check(FishController.All.Count==0,"old registrations removed");
            GameData.Clear();spawner=new GameObject("Release production FishSpawner");var component=spawner.AddComponent<FishSpawner>();
            component.fishPrefab=SpeciesRegistry.Get().common.First().gameObject;
            typeof(FishSpawner).GetMethod("Start",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(component,null);
            component.enabled=false;UnityEngine.Object.DestroyImmediate(spawner);spawner=null;
            fish.AddRange(FishController.All);
            check(fish.Count==11,"real fresh-scene spawn path restores eleven fish");
            foreach(var saved in expected)
            {
                var f=fish.Single(x=>x.GetComponent<FishIdentity>().Id==saved.fishId);
                check(JsonUtility.ToJson(TankSave.Capture(f))==JsonUtility.ToJson(saved),"restored identity/state/memory/relationships");
                check(f.GetComponent<FishBrainAgent>()!=null,"brain attached after load");
                Finpals.NeuralShadow.NeuralLivePilot.EnsurePromotedCapabilities(f);
            }
            check(fish.Select(f=>f.GetComponent<FishIdentity>().Id).Distinct().Count()==11,"no duplicated loaded IDs");
            var configuration=fish.Select(f=>new{species=FishSpecies.IdOf(f),mode=f.GetComponent<FishBrainAgent>().Mode.ToString(),implementation=f.GetComponent<FishBrainAgent>().Implementation.ToString(),interval=f.GetComponent<FishBrainAgent>().DecisionInterval,capabilities=FishCapabilities.Query(f).ToString()}).ToArray();
            File.WriteAllText(BrainReleaseCoverageAudit.OutputRoot+"/save-load-startup.json",JsonConvert.SerializeObject(new{status="PASS",checks,fishCount=11,schema=TankSave.CurrentSchemaVersion,configuration,actualSpawner=true,isolatedScene=true,fullFishPayloadPreserved=true},Formatting.Indented));
        }
        finally
        {
            if(spawner!=null)UnityEngine.Object.DestroyImmediate(spawner);
            GameData.StartingPair.Clear();GameData.StartingPair.AddRange(pair);
            if(existed)PlayerPrefs.SetString("pf_tank_v1",original);else PlayerPrefs.DeleteKey("pf_tank_v1");PlayerPrefs.Save();
        }
    }
}
