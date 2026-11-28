using UnityEngine;
namespace EasyCharacterAnimation
{
    [DisallowMultipleComponent]
    public sealed class AttachmentSocket : MonoBehaviour
    {
        public string socketId = "WeaponSocket";
        public static AttachmentSocket Find(GameObject character, string id)
        {
            foreach (var socket in character.GetComponentsInChildren<AttachmentSocket>(true))
                if (socket.socketId == id) return socket;
            return null;
        }
    }
}
