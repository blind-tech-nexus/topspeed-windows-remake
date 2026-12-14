using System;

namespace TopSpeed.Runtime
{
    internal interface IFileDialogs
    {
        void PickAudioFile(Action<string?> onCompleted);
        void PickFolder(string? initialFolder, Action<string?> onCompleted);
        // Messenger attachments accept documents, images, audio, and video, so
        // the messenger uses its own picker and validates the selected file
        // against the shared SideMessageRules limits.
        void PickMessengerFile(Action<string?> onCompleted);
    }
}



