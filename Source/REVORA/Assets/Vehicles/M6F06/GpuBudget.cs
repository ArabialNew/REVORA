using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Revora {
    // Read-only NVML telemetry. Board power and temperature stay under driver control.
    public sealed class GpuBudget {
        [StructLayout(LayoutKind.Sequential)] struct Usage {public uint gpu,memory;}
        [DllImport("nvml.dll")] static extern int nvmlInit_v2();
        [DllImport("nvml.dll")] static extern int nvmlShutdown();
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out IntPtr device);
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr device,out Usage usage);
        readonly int[] targets={0,55,65,75,85,95};
        IntPtr device;
        bool initialized;
        int index,limit;
        float next,average;
        public string Label=>device==IntPtr.Zero?"Недоступно":index==0?"Выкл.":targets[index]+" %";
        public GpuBudget(){
            index=Mathf.Clamp(PlayerPrefs.GetInt("GpuTarget",3),0,targets.Length-1);
            if(SystemInfo.graphicsDeviceVendorID!=0x10de)return;
            try{
                initialized=nvmlInit_v2()==0;
                if(initialized && nvmlDeviceGetHandleByIndex_v2(0,out var gpu)==0 &&
                    nvmlDeviceGetUtilizationRates(gpu,out var sample)==0){
                    device=gpu;
                    Debug.Log($"GPU feedback: {sample.gpu}% load, target {Label}");
                }
            }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
        }
        public void Close(){if(initialized)nvmlShutdown();}
        public void Change(int dir){
            if(device==IntPtr.Zero)return;
            index=(index+(dir<0?-1:1)+targets.Length)%targets.Length;
            if(!Application.isBatchMode)PlayerPrefs.SetInt("GpuTarget",index);
            limit=0;
        }
        public static int Adjust(int cap,int current,float load,int target){
            float delta=target-load;
            if(Mathf.Abs(delta)<5)return current;
            return Mathf.Clamp(Mathf.RoundToInt(current*Mathf.Clamp(1+.006f*delta,.84f,1.10f)),20,cap);
        }
        public int Apply(int cap){
            if(device==IntPtr.Zero || index==0 || Application.isBatchMode)return cap;
            int ceiling=cap<0?500:cap;
            if(limit==0){limit=Math.Min(60,ceiling);average=targets[index];next=Time.unscaledTime+1;}
            limit=Math.Min(limit,ceiling);
            if(Time.unscaledTime>=next){
                next=Time.unscaledTime+.85f;
                if(nvmlDeviceGetUtilizationRates(device,out var sample)!=0){device=IntPtr.Zero;return cap;}
                average=Mathf.Lerp(average,sample.gpu,.65f);
                limit=Adjust(ceiling,limit,average,targets[index]);
            }
            return limit;
        }
    }
}
