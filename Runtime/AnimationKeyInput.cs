using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EasyCharacterAnimation
{
    public static class AnimationKeyInput
    {
        static readonly Dictionary<KeyCode,Key> cache=new Dictionary<KeyCode,Key>();
        static Key Resolve(KeyCode code)
        {
            if(cache.TryGetValue(code,out var key))return key;
            string name=code.ToString();
            if(name.StartsWith("Alpha",StringComparison.Ordinal))name="Digit"+name.Substring(5);
            else if(name.StartsWith("Keypad",StringComparison.Ordinal))name="Numpad"+name.Substring(6);
            switch(code)
            {
                case KeyCode.Return:name="Enter";break;
                case KeyCode.LeftControl:name="LeftCtrl";break;
                case KeyCode.RightControl:name="RightCtrl";break;
                case KeyCode.LeftArrow:name="LeftArrow";break;
                case KeyCode.Quote:name="Quote";break;
                case KeyCode.LeftWindows:case KeyCode.LeftCommand:name="LeftMeta";break;
                case KeyCode.RightWindows:case KeyCode.RightCommand:name="RightMeta";break;
            }
            if(!Enum.TryParse(name,true,out key))key=Key.None;cache[code]=key;return key;
        }
        public static bool Supported(KeyCode code)=>code!=KeyCode.None&&Resolve(code)!=Key.None;
        public static bool Pressed(KeyCode code)
        {
            if(code==KeyCode.None)return false;
#if ENABLE_INPUT_SYSTEM
            var keyboard=Keyboard.current;var key=Resolve(code);return keyboard!=null&&key!=Key.None&&keyboard[key].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(code);
#else
            return false;
#endif
        }
    }
}
