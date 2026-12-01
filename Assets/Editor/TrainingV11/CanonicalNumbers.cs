using System;

namespace Finpals.TrainingV11
{
    // Storage round-trips make each binary64 operation boundary explicit, even
    // on runtimes permitted to retain wider intermediates in registers.
    public static class CanonicalNumbers
    {
        public static double Binary64(double value)=>BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(value));
        public static double Add(double a,double b)=>Binary64(Binary64(a)+Binary64(b));
        public static double Divide(double a,double b)=>Binary64(Binary64(a)/Binary64(b));
        public static double Distance(float value)=>Divide((double)value,Add((double)value,10.0));
        public static double Stat(float value)=>Divide((double)value,10.0);
        public static double Coordinate(float value)=>Divide((double)value,10000.0);
        public static double Population(int value)=>Divide((double)value,Add((double)value,10.0));
        public static double Age(long ms){double seconds=Divide((double)ms,1000.0);return Divide(seconds,Add(seconds,120.0));}
        public static float Emit(double value,bool signed=false)
        {
            if(double.IsNaN(value)||double.IsInfinity(value))throw new FormatException("Nonfinite canonical feature");
            value=Binary64(value);double low=signed?-1.0:0.0;
            if(value<low)value=low;if(value>1.0)value=1.0;
            // Physical binary32 storage boundary; never hash decimal rendering.
            float final=BitConverter.ToSingle(BitConverter.GetBytes((float)value),0);
            return final==0f?0f:final;
        }
    }
}
