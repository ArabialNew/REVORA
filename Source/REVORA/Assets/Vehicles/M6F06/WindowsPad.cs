#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Revora {
    // Some Windows backends expose an XInput slot without creating a Unity
    // Gamepad. Only bridge that gap; always prefer native Input System devices.
    public sealed class WindowsPad : MonoBehaviour {
        [StructLayout(LayoutKind.Sequential)]
        struct State {
            public uint packet;
            public ushort buttons;
            public byte lt,rt;
            public short lx,ly,rx,ry;
        }
        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint slot,out State state);
        [DllImport("xinput1_4.dll")] static extern uint XInputSetState(uint slot,ref uint motors);
        Gamepad bridge;
        uint slot,packet;
        float nextScan;
        void OnEnable()=>InputSystem.onBeforeUpdate+=Read;
        void OnDisable(){
            InputSystem.onBeforeUpdate-=Read;
            Disconnect();
        }
        public bool Vibrate(Gamepad pad,float l,float r){
            if(bridge==null || pad!=bridge)return false;
            uint motors=(uint)(65535*Mathf.Clamp01(l))|((uint)(65535*Mathf.Clamp01(r))<<16);
            XInputSetState(slot,ref motors);
            return true;
        }
        void Disconnect(){
            if(bridge==null)return;
            Vibrate(bridge,0,0);
            if(bridge.added)InputSystem.RemoveDevice(bridge);
            bridge=null;
        }
        void Read(){
            if(InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
            if(!Application.isFocused && !Application.isBatchMode){Disconnect();return;}
            foreach(var other in Gamepad.all)
                if(other!=bridge && other.native){Disconnect();return;}
            if(bridge==null){
                if(Time.realtimeSinceStartup<nextScan)return;
                nextScan=Time.realtimeSinceStartup+1;
                for(slot=0;slot<4;slot++)if(XInputGetState(slot,out _)==0)break;
                if(slot==4)return;
                bridge=InputSystem.AddDevice<Gamepad>();
                packet=uint.MaxValue;
                Debug.Log($"REVORA XInput slot {slot} connected");
            }
            if(XInputGetState(slot,out var s)!=0){Disconnect();return;}
            if(s.packet==packet)return;
            packet=s.packet;
            var state=new GamepadState{
                leftStick=new Vector2(s.lx,s.ly)/32768f,rightStick=new Vector2(s.rx,s.ry)/32768f,
                leftTrigger=s.lt/255f,rightTrigger=s.rt/255f
            };
            void Map(int mask,GamepadButton key){if((s.buttons&mask)!=0)state=state.WithButton(key);}
            Map(1,GamepadButton.DpadUp);Map(2,GamepadButton.DpadDown);
            Map(4,GamepadButton.DpadLeft);Map(8,GamepadButton.DpadRight);
            Map(16,GamepadButton.Start);Map(32,GamepadButton.Select);
            Map(64,GamepadButton.LeftStick);Map(128,GamepadButton.RightStick);
            Map(256,GamepadButton.LeftShoulder);Map(512,GamepadButton.RightShoulder);
            Map(4096,GamepadButton.South);Map(8192,GamepadButton.East);
            Map(16384,GamepadButton.West);Map(32768,GamepadButton.North);
            InputSystem.QueueStateEvent(bridge,state);
        }
    }
}
#endif
