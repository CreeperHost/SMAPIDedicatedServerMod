using StardewValley;
using StardewValley.Menus;
using System;

namespace DedicatedServer.Chat
{
    internal class EventDrivenChatBox : ChatBox
    {
        public event EventHandler<ChatEventArgs> ChatReceived;

        public override void receiveChatMessage(long sourceFarmer, int chatKind, LocalizedContentManager.LanguageCode language, string message)
        {
            base.receiveChatMessage(sourceFarmer, chatKind, language, message);
            ChatReceived?.Invoke(this, new ChatEventArgs
            {
                SourceFarmerId = sourceFarmer,
                ChatKind = chatKind,
                LanguageCode = language,
                Message = message
            });
        }
    }
}
