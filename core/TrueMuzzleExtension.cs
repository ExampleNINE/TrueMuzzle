using UnityEngine;
using Verse;

namespace TrueMuzzle
{
    /// <summary>
    /// 允许通过 XML 为特定武器精准定义枪口位置。
    /// 它的优先级高于像素扫描，是专门留给 Mod 兼容性打补丁用的接口。
    /// </summary>
    public class TrueMuzzleExtension : DefModExtension
    {
        /// <summary>
        /// 枪口的偏移量 (X, Y)。
        /// (0, 0) 代表武器贴图的绝对中心。
        /// 例如：(0.8, 0.1) 表示枪口在偏右上方。
        /// </summary>
        public Vector2 muzzleOffset = Vector2.zero;

        /// <summary>
        /// 是否强制 TrueMuzzle 忽略这把武器（使用游戏原版逻辑）。
        /// 针对某些极其特殊的武器（比如从天而降的轨道打击器）非常有用。
        /// </summary>
        public bool ignoreTrueMuzzle = false;
    }
}