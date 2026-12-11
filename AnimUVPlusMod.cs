using AnimUV_Plus.Systems;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.SceneFlow;

namespace AnimUV_Plus
{
    public class AnimUVPlusMod : IMod
    {
        public static ILog log = LogManager.GetLogger($"{nameof(AnimUV_Plus)}.{nameof(AnimUVPlusMod)}").SetShowsErrorsInUI(false);

        public void OnLoad(UpdateSystem updateSystem)
        {

            string executableAssetPath = null;
            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
                executableAssetPath = asset.path;
            ShaderLoader.Load(executableAssetPath);

            updateSystem.UpdateAt<AnimUVEditorSystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<AnimUVMenuPauseSystem>(SystemUpdatePhase.PreCulling);
        }

        public void OnDispose()
        {
        }
    }
}
