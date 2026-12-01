using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Finpals.Training;

namespace Finpals.TrainingV11
{
    public static class TrainingContractV11
    {
        public const string Dataset="FINPALS-TrainingSample-1.1",Encoder="FINPALS-Features-1.1",Teacher="FINPALS-Teacher-1.0",Generator="FINPALS-DatasetGenerator-1.1";
        public static TrainingSchemaBinding Binding()=>new TrainingSchemaBinding {dataset=Dataset,encoder=Encoder};
        static JObject WireBinding(){var v=JObject.FromObject(Binding());v["generator"]=Generator;return v;}
        // Explicit conversion creates a new envelope. Source v1.0 is never mutated.
        public static FishTrainingSample FromV10(FishTrainingSample historical)
        {
            FishTrainingValidator.RequireValid(historical);
            return new FishTrainingSample {versions=Binding(),input=historical.input,metadata=historical.metadata,acceptedTeacherProposal=historical.acceptedTeacherProposal,analysis=historical.analysis};
        }
        public static FishTrainingSample NewFromInputs(TrainingInput input,TrainingMetadata metadata)=>new FishTrainingSample {versions=Binding(),input=input,metadata=metadata};
        static void CheckBinding(TrainingSchemaBinding versions)
        {if(versions==null||!JToken.DeepEquals(JToken.FromObject(versions),JToken.FromObject(Binding())))throw new FormatException("Wrong v1.1 teacher/schema/encoder binding; no implicit mixing");}
        internal static FishTrainingSample SemanticView(FishTrainingSample s)
        {
            if(s==null)throw new FormatException("Missing v1.1 sample");CheckBinding(s.versions);
            // Reuse the unchanged semantic validator through an explicit temporary
            // version envelope. Numeric feature generation never uses the old encoder.
            return new FishTrainingSample {input=s.input,metadata=s.metadata,acceptedTeacherProposal=s.acceptedTeacherProposal,analysis=s.analysis};
        }
        public static void CheckInput(FishTrainingSample s)=>FishTrainingValidator.CheckInput(SemanticView(s));
        public static void RequireValid(FishTrainingSample s)
        {
            FishTrainingValidator.RequireValid(SemanticView(s));
            var vector=CanonicalFeatureEncoder.EncodeInput(s.input);
            if(vector.Values.Length!=398)throw new FormatException("v1.1 must have 398 features");
            foreach(float v in vector.Values)if(float.IsNaN(v)||float.IsInfinity(v)||v < -1||v>1)throw new FormatException("Nonfinite/out-of-range feature");
        }
        public static string[] Validate(FishTrainingSample s,string fingerprint=null)
        {
            try{RequireValid(s);if(fingerprint!=null&&CanonicalFeatureEncoder.Fingerprint(s)!=fingerprint)throw new FormatException("Canonical fingerprint mismatch");return Array.Empty<string>();}
            catch(FormatException e){return new[]{e.Message};}
        }
        public static string Serialize(FishTrainingSample s)
        {
            RequireValid(s);var token=JObject.Parse(FishTrainingJson.Serialize(SemanticView(s)));
            token["versions"]["dataset"]=Dataset;token["versions"]["encoder"]=Encoder;
            ((JObject)token["versions"]).Property("encoder").AddAfterSelf(new JProperty("generator",Generator));
            return token.ToString(Formatting.None); // original canonical key order preserved
        }
        public static FishTrainingSample Deserialize(string json)
        {
            if(json==null||json.Length>262144)throw new FormatException("Missing/oversized JSON");
            var token=JToken.Parse(json,new JsonLoadSettings {DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
            if(!(token is JObject)||token["versions"]==null||!JToken.DeepEquals(token["versions"],WireBinding()))throw new FormatException("Wrong v1.1 binding");
            ((JObject)token["versions"]).Remove("generator");
            token["versions"]["dataset"]=TrainingVersions.Dataset;token["versions"]["encoder"]=TrainingVersions.Encoder;
            // Historical parser still enforces every required field/type/mask, then
            // the explicit new envelope is rebound and checked. No raw input repair.
            var result=FromV10(FishTrainingJson.Deserialize(token.ToString(Formatting.None)));RequireValid(result);return result;
        }
    }
}
