using System.Threading.Tasks;
using RiseOn.Auth;
using UnityEngine;
using UnityEngine.Networking;
namespace RiseOn.Leaderboard {
    internal static class PlayerPhoto {
        internal static async Task<RiseOn.Auth.AuthResult<AuthPhoto>> Load(string url) {
            using var request = UnityWebRequestTexture.GetTexture(url);
            var operation = request.SendWebRequest(); var completion = new TaskCompletionSource<bool>();
            operation.completed += _ => completion.TrySetResult(true); if (operation.isDone) completion.TrySetResult(true); await completion.Task;
            if (request.result is not UnityWebRequest.Result.Success) return RiseOn.Auth.AuthResult<AuthPhoto>.Failure(new(AuthCode.PhotoFailed, "LoadPhoto", AuthSdk.State.Platform, request.error, "UnityWebRequest", request.responseCode.ToString()));
            var texture = DownloadHandlerTexture.GetContent(request);
            try { return RiseOn.Auth.AuthResult<AuthPhoto>.Success(texture == null ? null : new AuthPhoto(texture.EncodeToPNG())); }
            finally { if (texture != null) Object.Destroy(texture); }
        }
    }
}