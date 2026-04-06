using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TrueMuzzle
{
    public static class MuzzleScanner
    {
        // 使用更简洁的字典进行缓存
        private static readonly Dictionary<ThingDef, Vector2> offsetCache = new Dictionary<ThingDef, Vector2>();

        public static Vector2 GetMuzzleOffset(ThingDef weaponDef)
        {
            if (weaponDef == null) return Vector2.zero;

            // 优先从缓存读取，极大地提高性能
            if (offsetCache.TryGetValue(weaponDef, out Vector2 cachedOffset))
            {
                return cachedOffset;
            }

            // 如果没有缓存，则进行单次精准扫描
            Vector2 calculatedOffset = ScanTextureForMuzzle(weaponDef);
            offsetCache[weaponDef] = calculatedOffset;

            return calculatedOffset;
        }

        private static Vector2 ScanTextureForMuzzle(ThingDef weapon)
        {
            // 安全检查：如果没有贴图，直接返回原点
            Texture2D texture = weapon.graphicData?.Graphic?.MatSingle?.mainTexture as Texture2D;
            if (texture == null)
            {
                Log.Warning($"[TrueMuzzle] 武器 {weapon.defName} 缺少有效贴图，将使用默认发射点。");
                return Vector2.zero;
            }

            // 1. 安全地将贴图复制到内存中可读写的纹理 (解决原版无法读取压缩贴图的问题)
            RenderTexture renderTex = RenderTexture.GetTemporary(
                texture.width, texture.height, 0, RenderTextureFormat.Default, RenderTextureReadWrite.Linear);
            Graphics.Blit(texture, renderTex);

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = renderTex;

            Texture2D readableText = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            readableText.ReadPixels(new Rect(0, 0, renderTex.width, renderTex.height), 0, 0);
            readableText.Apply();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(renderTex);

            // 2. 获取所有像素
            Color32[] pixels = readableText.GetPixels32();
            int width = readableText.width;
            int height = readableText.height;

            // 3. 核心优化：寻找最右侧的非透明像素列，并计算该列非透明像素的平均高度（也就是枪管的正中心）
            int maxX = -1;
            int sumY = 0;
            int countY = 0;

            // 倒序遍历 X 轴（从右往左），找到第一个包含实体的列
            for (int x = width - 1; x >= 0; x--)
            {
                for (int y = 0; y < height; y++)
                {
                    // 透明度阈值设为 10，过滤掉一些贴图边缘的半透明杂边
                    if (pixels[y * width + x].a > 10)
                    {
                        if (maxX == -1) maxX = x; // 记录最右侧的 X 坐标

                        if (x == maxX) // 统计这最右侧一列的所有实体像素高度
                        {
                            sumY += y;
                            countY++;
                        }
                    }
                }
                if (maxX != -1) break; // 找到了最右侧边缘，立刻停止扫描，极大提升性能
            }

            // 4. 彻底清理临时纹理，杜绝内存泄漏！(原版 Mod 最大的败笔)
            UnityEngine.Object.Destroy(readableText);

            // 5. 数学转换：将像素坐标转换为 RimWorld 的世界坐标偏移比例
            if (maxX != -1 && countY > 0)
            {
                float averageY = (float)sumY / countY; // 枪口的中心高度

                // RimWorld 的原点在中心(0.5, 0.5)
                float widthFactor = ((float)maxX / width) - 0.5f;
                float heightFactor = (averageY / height) - 0.5f;

                // 根据 drawSize 修正最终偏移量
                Vector2 drawSize = weapon.graphicData.drawSize;
                return new Vector2(widthFactor * drawSize.x, heightFactor * drawSize.y);
            }

            return Vector2.zero;
        }
    }
}