using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Finpals.NeuralShadow
{
    // Exact Phase 10C.1 algorithm. Guard only selects a rescore, never a fuzzy winner.
    public sealed class CanonicalTargetResolver
    {
        public const double RelativeGuard = 4.76837158203125e-7;
        readonly Dictionary<string,double[]> weights = new Dictionary<string,double[]>();
        readonly double[] a=new double[512], b=new double[512], context=new double[128], slotInput=new double[153];
        public long Fallbacks { get; private set; }
        public CanonicalTargetResolver(byte[] bytes)
        {
            using(var reader=new BinaryReader(new MemoryStream(bytes),Encoding.ASCII))
            {
                if(Encoding.ASCII.GetString(reader.ReadBytes(8))!="FPCAN001") throw new InvalidDataException("Canonical weights header");
                int count=reader.ReadInt32(); if(count!=26) throw new InvalidDataException("Canonical weights count");
                for(int i=0;i<count;i++)
                {
                    int length=reader.ReadInt32(); if(length<1||length>64)throw new InvalidDataException("Weight name");
                    string name=Encoding.ASCII.GetString(reader.ReadBytes(length)); int rank=reader.ReadInt32(), size=1;
                    if(rank<1||rank>2)throw new InvalidDataException("Weight rank");
                    for(int d=0;d<rank;d++){int n=reader.ReadInt32();if(n<1||n>512)throw new InvalidDataException("Weight shape");size=checked(size*n);}
                    var values=new double[size]; for(int k=0;k<size;k++){values[k]=reader.ReadSingle();if(double.IsNaN(values[k])||double.IsInfinity(values[k]))throw new InvalidDataException("Weight value");}
                    weights.Add(name,values);
                }
                if(reader.BaseStream.Position!=reader.BaseStream.Length)throw new InvalidDataException("Trailing weights");
            }
        }
        public static bool Eligible(float[] x,int action,int slot)
        {
            if(action==3)return slot==0&&x[45]==1;
            if(action==5)return slot==0&&x[49]==1&&x[50]==1&&x[51]==1&&x[52]==0&&x[53]==1;
            if(action==6)return slot>=0&&slot<3&&x[125+slot*25]==1&&x[125+slot*25+17]==1;
            if((action!=7&&action!=8)||slot<0||slot>=12)return false;
            int start=200+slot*13, category=0;
            for(int i=1;i<8;i++)if(x[start+1+i]>x[start+1+category])category=i;
            return x[start]==1&&x[start+9]==1&&(action==7?category==3:category!=3&&category!=6&&category!=7);
        }
        public static int ArgMax(float[] scores,int start,int count)
        {
            int winner=0;
            for(int i=0;i<count;i++)
            {
                if(!float.IsFinite(scores[start+i]))throw new InvalidDataException("Nonfinite model output");
                if(scores[start+i]>scores[start+winner])winner=i;
            }
            return winner;
        }
        public int Head(float[] x,float[] scores,int start,int action)
        {
            int slots=action==6?3:12, width=action==6?25:13, first=action==6?125:200;
            int winner=-1, count=0; double top=double.NegativeInfinity, second=double.NegativeInfinity;
            for(int i=0;i<slots;i++)
            {
                if(!Eligible(x,action,i))continue;
                double score=scores[start+i];if(double.IsNaN(score)||double.IsInfinity(score))throw new InvalidDataException("Nonfinite eligible target score");
                count++;
                if(score>top){second=top;top=score;winner=i;}else if(score>second)second=score;
            }
            if(winner<0)return -1;
            for(int i=0;i<winner;i++)
            {
                if(!Eligible(x,action,i))continue; bool equal=true;
                for(int j=0;j<width;j++)if(x[first+i*width+j]!=x[first+winner*width+j]){equal=false;break;}
                if(equal){winner=i;break;}
            }
            if(count>1 && top-second<=RelativeGuard*Math.Max(1.0,Math.Abs(top)))
            {
                Fallbacks++; CanonicalContext(x); top=double.NegativeInfinity;winner=-1;
                for(int i=0;i<slots;i++)
                {
                    if(!Eligible(x,action,i))continue;
                    double score=CanonicalSlot(x,action,i);
                    if(score>top){top=score;winner=i;}
                }
            }
            return winner;
        }
        void Dense(string name,double[] input,int inputs,double[] output,int outputs,bool relu)
        {
            var w=weights[name+".weight"];var bias=weights[name+".bias"];
            if(w.Length!=inputs*outputs||bias.Length!=outputs)throw new InvalidDataException("Canonical weight dimensions");
            for(int i=0;i<outputs;i++)
            {
                // Fixed sample/slot dimensions and binary64 accumulation. Bias follows dot.
                double sum=0; int row=i*inputs;
                for(int j=0;j<inputs;j++)sum+=w[row+j]*input[j];
                sum+=bias[i]; output[i]=relu?Math.Max(sum,0):sum;
            }
        }
        void CanonicalContext(float[] x)
        {
            for(int i=0;i<398;i++)a[i]=x[i];
            Dense("action.0",a,398,b,512,true); Dense("action.2",b,512,a,256,true); Dense("action.4",a,256,context,128,true);
        }
        double CanonicalSlot(float[] x,int action,int slot)
        {
            int width=action==6?25:13, start=(action==6?125:200)+slot*width;
            Array.Copy(context,slotInput,128);for(int i=0;i<width;i++)slotInput[128+i]=x[start+i];
            string head="heads."+action;
            Dense(head+".0",slotInput,128+width,a,128,true);Dense(head+".2",a,128,b,64,true);Dense(head+".4",b,64,a,1,false);
            return a[0];
        }
        public double[] CanonicalScores(float[] x,int action)
        {
            CanonicalContext(x);var result=new double[action==6?3:12];
            for(int i=0;i<result.Length;i++)result[i]=CanonicalSlot(x,action,i);return result;
        }
        public NeuralDecision Decode(float[] x,float[] outputs)
        {
            if(x.Length!=398||outputs.Length!=36)throw new ArgumentException("Model shape");
            var d=new NeuralDecision { action=ArgMax(outputs,0,9),social=Head(x,outputs,9,6),location=Head(x,outputs,12,7),obj=Head(x,outputs,24,8),target=-1 };
            if(d.action==3||d.action==5)d.target=Eligible(x,d.action,0)?0:-1;
            else if(d.action==6)d.target=d.social;else if(d.action==7)d.target=d.location;else if(d.action==8)d.target=d.obj;
            return d;
        }
    }
    [Serializable] public struct NeuralDecision { public int action,target,social,location,obj; }
}
