using Cysharp.Threading.Tasks;
using RiseOn.Auth;
using RiseOn.Core;
using UnityEngine;
using UnityEngine.Networking;
namespace RiseOn.Leaderboard {
    internal static class PlayerPhoto {
        internal static async UniTask<Result<AuthPhoto, AuthCode>> Load(string url) {
            using var request = UnityWebRequestTexture.GetTexture(url);
            var operation = request.SendWebRequest(); var completion = new UniTaskCompletionSource<bool>();
            operation.completed += _ => completion.TrySetResult(true); if (operation.isDone) completion.TrySetResult(true); await completion.Task;
            if (request.result is not UnityWebRequest.Result.Success) return Result<AuthPhoto, AuthCode>.Failure(AuthCode.PhotoFailed, new("LoadPhoto", string.IsNullOrWhiteSpace(request.error) ? "The player photo download failed." : request.error, "UnityWebRequest", request.responseCode.ToString()));
            var texture = DownloadHandlerTexture.GetContent(request);
            try { return Result<AuthPhoto, AuthCode>.Success(texture == null ? null : new AuthPhoto(texture.EncodeToPNG()), AuthCode.Success); }
            finally { if (texture != null) Object.Destroy(texture); }
        }
    }
}