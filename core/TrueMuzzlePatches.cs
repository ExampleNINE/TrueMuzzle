using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace TrueMuzzle
{
    // 这个类在游戏启动时自动运行，负责加载我们的 Harmony 补丁
    [StaticConstructorOnStartup]
    public static class TrueMuzzleMain
    {
        // 核心优化：使用 ConditionalWeakTable 彻底解决原版 Dictionary 导致内存泄漏的问题
        public static readonly ConditionalWeakTable<Thing, WeaponDrawData> DrawCache = new ConditionalWeakTable<Thing, WeaponDrawData>();

        static TrueMuzzleMain()
        {
            var harmony = new Harmony("com.truemuzzle.mod");
            harmony.PatchAll();
            Log.Message("[TrueMuzzle] 核心补丁已加载 - 告别半空射击！");
        }
    }

    // 用于存储武器实时渲染位置和角度的数据结构
    public class WeaponDrawData
    {
        public Vector3 Location;
        public float Angle;

        public WeaponDrawData(Vector3 loc, float ang)
        {
            Location = loc;
            Angle = ang;
        }
    }

    // 补丁 1：在小人渲染武器瞄准时，静默记录下此时的坐标和旋转角度
    [HarmonyPatch(typeof(PawnRenderUtility), "DrawEquipmentAiming")]
    public static class Patch_DrawEquipmentAiming
    {
        public static void Prefix(Thing eq, Vector3 drawLoc, float aimAngle)
        {
            if (eq == null) return;

            // 使用 Remove 和 Add 来确保刷新数据，兼容旧版 .NET 框架的弱引用表写法
            TrueMuzzleMain.DrawCache.Remove(eq);
            TrueMuzzleMain.DrawCache.Add(eq, new WeaponDrawData(drawLoc, aimAngle));
        }
    }

    // 补丁 2：拦截子弹生成的瞬间，篡改子弹的起始点 (对标原版的 Projectile_Launch.cs)
    [HarmonyPatch(typeof(Projectile), "Launch", typeof(Thing), typeof(Vector3), typeof(LocalTargetInfo), typeof(LocalTargetInfo), typeof(ProjectileHitFlags), typeof(bool), typeof(Thing), typeof(ThingDef))]
    public static class Patch_Projectile_Launch
    {
        public static void Prefix(ref Vector3 origin, Thing equipment)
        {
            if (equipment == null) return;

            // 1. 检查 XML 扩展（最高优先级）：如果其他 Mod 作者或者我们手动指定了坐标，优先使用
            var extension = equipment.def.GetModExtension<TrueMuzzleExtension>();
            if (extension != null && extension.ignoreTrueMuzzle) return;

            // 2. 获取刚才补丁 1 记录的武器渲染位置数据
            if (!TrueMuzzleMain.DrawCache.TryGetValue(equipment, out var drawData)) return;

            // 3. 获取枪口偏移量 (优先读取 XML 配置，其次使用我们的极速像素扫描)
            Vector2 offset2D = (extension != null && extension.muzzleOffset != Vector2.zero)
                ? extension.muzzleOffset
                : MuzzleScanner.GetMuzzleOffset(equipment.def);

            if (offset2D == Vector2.zero) return;

            // 4. 优美的 3D 向量转换与旋转计算
            // 当小人向左瞄准时（角度在 200 到 340 之间），贴图会翻转，所以 Y 轴偏移量需要取反
            // 这部分逻辑与原版兼容，但我们用三元运算符将其写得更精简
            bool isFlipped = drawData.Angle > 200f && drawData.Angle < 340f;
            Vector3 offset3D = new Vector3(offset2D.x, 0, isFlipped ? -offset2D.y : offset2D.y);

            // 减去 90 度是因为 RimWorld 的默认武器贴图是朝向右侧（0度），而游戏的前方是向上（90度）
            offset3D = offset3D.RotatedBy(drawData.Angle - 90f);

            // 5. 最终覆写：将子弹的起始点精准定位到枪管末端
            origin = drawData.Location + offset3D;
        }
    }
}