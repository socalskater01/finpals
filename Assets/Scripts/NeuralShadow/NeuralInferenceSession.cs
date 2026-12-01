using System;
using System.IO;
using Unity.InferenceEngine;
using UnityEngine;

namespace Finpals.NeuralShadow
{
    // One main-thread CPU worker shared by staggered agents. Never schedules gameplay.
    public sealed class NeuralInferenceSession : IDisposable
    {
        static readonly string[] Outputs={"action_logits","social_logits","location_logits","object_logits"};
        static readonly int[] Widths={9,3,12,12};
        Worker worker; Tensor<float> input;
        public CanonicalTargetResolver Resolver { get; private set; }
        public NeuralInferenceSession(string modelPath="FinpalsNeural/finpals-student-fp32",string weightsPath="FinpalsNeural/canonical-weights")
        {
            try
            {
                var asset=Resources.Load<ModelAsset>(modelPath); var weights=Resources.Load<TextAsset>(weightsPath);
                if(asset==null||weights==null)throw new FileNotFoundException("FINPALS shadow inference assets unavailable");
                Resolver=new CanonicalTargetResolver(weights.bytes);
                var model=ModelLoader.Load(asset);
                if(model.inputs.Count!=1||model.inputs[0].name!="features"||model.outputs.Count!=4)throw new InvalidDataException("FINPALS model contract mismatch");
                worker=new Worker(model,BackendType.CPU); input=new Tensor<float>(new TensorShape(1,398));
            }
            catch { Dispose();throw; }
        }
        public void Infer(float[] features,float[] output)
        {
            if(features==null||features.Length!=398||output==null||output.Length!=36)throw new ArgumentException("Expected 398 inputs and 36 outputs");
            for(int i=0;i<features.Length;i++)if(!float.IsFinite(features[i]))throw new ArgumentException("Nonfinite feature");
            if(worker==null)throw new ObjectDisposedException(nameof(NeuralInferenceSession));
            input.Upload(features);worker.Schedule(input);int offset=0;
            for(int head=0;head<4;head++)
            {
                var tensor=worker.PeekOutput(Outputs[head]) as Tensor<float>;
                if(tensor==null||tensor.shape.rank!=2||tensor.shape[0]!=1||tensor.shape[1]!=Widths[head])throw new InvalidDataException("Output shape mismatch");
                // Blocking read ensures telemetry includes completion, not merely scheduling.
                tensor.CompleteAllPendingOperations();
                var data=tensor.AsReadOnlySpan();
                for(int i=0;i<Widths[head];i++){float value=data[i];if(!float.IsFinite(value))throw new InvalidDataException("Nonfinite output");output[offset++]=value;}
            }
        }
        public void Dispose()
        {
            try { input?.Dispose(); } finally { input=null;try { worker?.Dispose(); } finally { worker=null; } }
        }
    }
}
