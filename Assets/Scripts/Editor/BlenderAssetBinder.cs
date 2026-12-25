using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Runtime.Profiles;
using WhereKingdomsGrow.Runtime.Visuals;

namespace WhereKingdomsGrow.Editor
{
    public sealed class BlenderBindReport
    {
        public int BoundBuildings;
        public int BoundCharacters;
        public int BoundNodes;
        public int BoundProps;
        public int TotalBound => BoundBuildings + BoundCharacters + BoundNodes + BoundProps;
        public List<string> BoundPaths = new List<string>();
        public List<string> Warnings = new List<string>();
    }

    public sealed class BlenderAuditIssue
    {
        public string AssetName;
        public string Message;
        public bool IsError;
    }

    /// <summary>
    /// Phase 4 automated Blender (.fbx / .glb / .gltf / .prefab) drop-in binder & asset quality auditor.
    /// Converts standardized Blender exports into clean Unity Prefabs (with VillagerAnimatorBridge on characters)
    /// and binds them directly into VisualRegistrySO without touching gameplay or UI code.
    /// </summary>
    public static class BlenderAssetBinder
    {
        public const string DefaultArtRoot = "Assets/Art/Blender";
        public const string DefaultPrefabOut = "Assets/Prefabs/Blender";
        public const string DefaultVisualRegistryPath = "Assets/Resources/VisualRegistry.asset";

        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".fbx",
            ".glb",
            ".gltf",
            ".prefab"
        };

        /// <summary>
        /// Ensures standard Phase 4 Blender Art & Prefab folders exist and writes a drop-in README guide.
        /// </summary>
        public static void EnsureBlenderFolders()
        {
            string[] folders =
            {
                "Assets/Art/Blender/Buildings",
                "Assets/Art/Blender/Characters",
                "Assets/Art/Blender/Environment",
                "Assets/Art/Blender/Props",
                "Assets/Art/Blender/Textures",
                "Assets/Prefabs/Blender/Buildings",
                "Assets/Prefabs/Blender/Characters",
                "Assets/Prefabs/Blender/Environment",
                "Assets/Prefabs/Blender/Props"
            };

            for (int i = 0; i < folders.Length; i++)
                EnsureFolder(folders[i]);

            string readmeAssetPath = DefaultArtRoot + "/README.txt";
            string readmeDiskPath = ToDiskPath(readmeAssetPath);
            string readmeContent = BuildReadmeText();

            bool shouldWrite = !File.Exists(readmeDiskPath);
            if (!shouldWrite)
            {
                string existing = File.ReadAllText(readmeDiskPath, Encoding.UTF8);
                shouldWrite = !string.Equals(existing, readmeContent, StringComparison.Ordinal);
            }

            if (shouldWrite)
            {
                File.WriteAllText(readmeDiskPath, readmeContent, Encoding.UTF8);
                AssetDatabase.ImportAsset(readmeAssetPath, ImportAssetOptions.ForceUpdate);
            }
        }

        /// <summary>
        /// Scans artRootAssetPath/{Buildings,Characters,Environment,Props} for .fbx/.glb/.gltf/.prefab assets,
        /// saves clean Unity Prefabs under prefabOutAssetPath, and upserts references into VisualRegistrySO.
        /// </summary>
        public static BlenderBindReport BindFromFolder(
            string artRootAssetPath,
            string prefabOutAssetPath,
            VisualRegistrySO registry,
            bool switchToBlenderMode = false)
        {
            var report = new BlenderBindReport();
            if (registry == null)
            {
                report.Warnings.Add("VisualRegistrySO is null — aborted binding.");
                return report;
            }

            if (string.IsNullOrWhiteSpace(artRootAssetPath) || string.IsNullOrWhiteSpace(prefabOutAssetPath))
            {
                report.Warnings.Add("artRootAssetPath or prefabOutAssetPath is empty.");
                return report;
            }

            string artRoot = NormalizeAssetPath(artRootAssetPath);
            string prefabOut = NormalizeAssetPath(prefabOutAssetPath);

            BindBuildingsFolder(artRoot, prefabOut, registry, report);
            BindCharactersFolder(artRoot, prefabOut, registry, report);
            BindEnvironmentFolder(artRoot, prefabOut, registry, report);
            BindPropsFolder(artRoot, prefabOut, registry, report);

            if (switchToBlenderMode && report.TotalBound > 0)
                registry.DefaultRenderMode = VisualRenderMode.BlenderCustomAssets;

            EditorUtility.SetDirty(registry);
            return report;
        }

        /// <summary>
        /// Binds assets from the standard project folders (Assets/Art/Blender -> Assets/Prefabs/Blender -> VisualRegistry.asset).
        /// </summary>
        public static BlenderBindReport BindProjectAssets(bool switchToBlenderMode = false)
        {
            EnsureBlenderFolders();
            var registry = AssetDatabase.LoadAssetAtPath<VisualRegistrySO>(DefaultVisualRegistryPath);
            if (registry == null)
            {
                var emptyReport = new BlenderBindReport();
                emptyReport.Warnings.Add($"VisualRegistrySO not found at '{DefaultVisualRegistryPath}'. Run Setup Main Scene first.");
                return emptyReport;
            }

            var report = BindFromFolder(DefaultArtRoot, DefaultPrefabOut, registry, switchToBlenderMode);
            AssetDatabase.SaveAssets();
            return report;
        }

        /// <summary>
        /// Audits every assigned non-null prefab in VisualRegistrySO for missing meshes, null materials,
        /// pink error shaders, invalid ground pivot (bounds.min.y), and oversized building XZ extents.
        /// </summary>
        public static List<BlenderAuditIssue> AuditVisualRegistry(VisualRegistrySO registry)
        {
            var issues = new List<BlenderAuditIssue>();
            if (registry == null)
            {
                issues.Add(new BlenderAuditIssue
                {
                    AssetName = "VisualRegistry",
                    Message = "VisualRegistrySO is null.",
                    IsError = true
                });
                return issues;
            }

            if (registry.BuildingOverrides != null)
            {
                for (int i = 0; i < registry.BuildingOverrides.Count; i++)
                {
                    var entry = registry.BuildingOverrides[i];
                    if (entry.SitePrefab != null)
                        AuditPrefab(entry.SitePrefab, $"BLD_{entry.Type}_Stage0", issues, isBuilding: true, buildingType: entry.Type);
                    if (entry.FramePrefab != null)
                        AuditPrefab(entry.FramePrefab, $"BLD_{entry.Type}_Stage1", issues, isBuilding: true, buildingType: entry.Type);
                    if (entry.FinishedPrefab != null)
                        AuditPrefab(entry.FinishedPrefab, $"BLD_{entry.Type}_Stage2", issues, isBuilding: true, buildingType: entry.Type);
                }
            }

            if (registry.ResourceNodeOverrides != null)
            {
                for (int i = 0; i < registry.ResourceNodeOverrides.Count; i++)
                {
                    var entry = registry.ResourceNodeOverrides[i];
                    if (entry.Prefab != null)
                        AuditPrefab(entry.Prefab, $"ENV_{entry.Type}", issues, isBuilding: false, buildingType: default);
                }
            }

            if (registry.VillagerMalePrefab != null)
                AuditPrefab(registry.VillagerMalePrefab, "CHR_Villager_Male", issues, isBuilding: false, buildingType: default);
            if (registry.VillagerFemalePrefab != null)
                AuditPrefab(registry.VillagerFemalePrefab, "CHR_Villager_Female", issues, isBuilding: false, buildingType: default);
            if (registry.BuffaloPrefab != null)
                AuditPrefab(registry.BuffaloPrefab, "CHR_Buffalo", issues, isBuilding: false, buildingType: default);
            if (registry.WolfPrefab != null)
                AuditPrefab(registry.WolfPrefab, "CHR_Wolf", issues, isBuilding: false, buildingType: default);
            if (registry.BanditPrefab != null)
                AuditPrefab(registry.BanditPrefab, "CHR_Bandit", issues, isBuilding: false, buildingType: default);
            if (registry.TradeBoatPrefab != null)
                AuditPrefab(registry.TradeBoatPrefab, "PRP_TradeBoat", issues, isBuilding: false, buildingType: default);
            if (registry.RiverLanternPrefab != null)
                AuditPrefab(registry.RiverLanternPrefab, "PRP_RiverLantern", issues, isBuilding: false, buildingType: default);

            return issues;
        }

        [MenuItem("Where Kingdoms Grow/Bind Blender Assets (.fbx -> VisualRegistry)")]
        public static void BindBlenderAssetsMenu()
        {
            var report = BindProjectAssets(switchToBlenderMode: true);
            string summary =
                $"Bound {report.TotalBound} asset(s) " +
                $"(Buildings: {report.BoundBuildings}, Characters: {report.BoundCharacters}, " +
                $"Nodes: {report.BoundNodes}, Props: {report.BoundProps}).";

            Debug.Log($"[WKG] BlenderAssetBinder: {summary}");
            for (int i = 0; i < report.Warnings.Count; i++)
                Debug.LogWarning($"[WKG] BlenderAssetBinder warning: {report.Warnings[i]}");

            EditorUtility.DisplayDialog(
                "Where Kingdoms Grow — Bind Blender Assets",
                summary + (report.Warnings.Count > 0 ? $"\nWarnings: {report.Warnings.Count} (check Console)." : "\nAll matched assets bound cleanly!"),
                "OK");
        }

        [MenuItem("Where Kingdoms Grow/Audit VisualRegistry Assets")]
        public static void AuditVisualRegistryMenu()
        {
            var registry = AssetDatabase.LoadAssetAtPath<VisualRegistrySO>(DefaultVisualRegistryPath);
            var issues = AuditVisualRegistry(registry);

            int errors = 0;
            int warnings = 0;
            for (int i = 0; i < issues.Count; i++)
            {
                var issue = issues[i];
                if (issue.IsError)
                {
                    errors++;
                    Debug.LogError($"[WKG] Audit ERROR [{issue.AssetName}]: {issue.Message}");
                }
                else
                {
                    warnings++;
                    Debug.LogWarning($"[WKG] Audit WARN [{issue.AssetName}]: {issue.Message}");
                }
            }

            string summary = issues.Count == 0
                ? "VisualRegistry audit passed with 0 errors and 0 warnings!"
                : $"VisualRegistry audit found {errors} error(s) and {warnings} warning(s). Check Console for details.";

            Debug.Log($"[WKG] {summary}");
            EditorUtility.DisplayDialog("Where Kingdoms Grow — Audit VisualRegistry", summary, "OK");
        }

        /// <summary>
        /// Unity batchmode entrypoint: -executeMethod WhereKingdomsGrow.Editor.BlenderAssetBinder.BatchBindBlenderAssets
        /// </summary>
        public static void BatchBindBlenderAssets()
        {
            var report = BindProjectAssets(switchToBlenderMode: true);
            Debug.Log(
                $"[WKG] BatchBindBlenderAssets completed: TotalBound={report.TotalBound} " +
                $"(Buildings={report.BoundBuildings}, Characters={report.BoundCharacters}, " +
                $"Nodes={report.BoundNodes}, Props={report.BoundProps}), Warnings={report.Warnings.Count}");

            for (int i = 0; i < report.Warnings.Count; i++)
                Debug.LogWarning($"[WKG] BatchBind warning: {report.Warnings[i]}");
        }

        // ==================== CATEGORY BINDERS ====================

        private static void BindBuildingsFolder(
            string artRoot,
            string prefabOut,
            VisualRegistrySO registry,
            BlenderBindReport report)
        {
            List<string> assetPaths = CollectSupportedAssetPaths(artRoot + "/Buildings");
            if (assetPaths.Count == 0) return;

            string outCategoryDir = prefabOut + "/Buildings";
            EnsureFolder(outCategoryDir);

            for (int i = 0; i < assetPaths.Count; i++)
            {
                string srcPath = assetPaths[i];
                string stem = Path.GetFileNameWithoutExtension(srcPath);
                if (!TryParseBuildingFileName(stem, out BuildingType buildingType, out int stage))
                {
                    report.Warnings.Add($"Skipped unrecognized building filename '{stem}' ({srcPath}). Expected BLD_<BuildingType>[_Stage0|_Stage1|_Stage2].");
                    continue;
                }

                var srcGo = AssetDatabase.LoadAssetAtPath<GameObject>(srcPath);
                if (srcGo == null)
                {
                    report.Warnings.Add($"Could not load GameObject from '{srcPath}'.");
                    continue;
                }

                string outPrefabPath = $"{outCategoryDir}/{stem}.prefab";
                GameObject saved = SaveCleanPrefab(srcGo, stem, outPrefabPath, attachAnimatorBridge: false, report);
                if (saved == null) continue;

                UpsertBuildingOverride(registry, buildingType, stage, saved);
                report.BoundBuildings++;
                report.BoundPaths.Add(outPrefabPath);
            }
        }

        private static void BindCharactersFolder(
            string artRoot,
            string prefabOut,
            VisualRegistrySO registry,
            BlenderBindReport report)
        {
            List<string> assetPaths = CollectSupportedAssetPaths(artRoot + "/Characters");
            if (assetPaths.Count == 0) return;

            string outCategoryDir = prefabOut + "/Characters";
            EnsureFolder(outCategoryDir);

            for (int i = 0; i < assetPaths.Count; i++)
            {
                string srcPath = assetPaths[i];
                string stem = Path.GetFileNameWithoutExtension(srcPath);

                bool recognized =
                    stem == "CHR_Villager_Male" ||
                    stem == "CHR_Villager_Female" ||
                    stem == "CHR_Buffalo" ||
                    stem == "CHR_Wolf" ||
                    stem == "CHR_Bandit";

                if (!recognized)
                {
                    report.Warnings.Add($"Skipped unrecognized character filename '{stem}' ({srcPath}). Expected CHR_Villager_Male/Female, CHR_Buffalo, CHR_Wolf, or CHR_Bandit.");
                    continue;
                }

                var srcGo = AssetDatabase.LoadAssetAtPath<GameObject>(srcPath);
                if (srcGo == null)
                {
                    report.Warnings.Add($"Could not load GameObject from '{srcPath}'.");
                    continue;
                }

                string outPrefabPath = $"{outCategoryDir}/{stem}.prefab";
                GameObject saved = SaveCleanPrefab(srcGo, stem, outPrefabPath, attachAnimatorBridge: true, report);
                if (saved == null) continue;

                switch (stem)
                {
                    case "CHR_Villager_Male": registry.VillagerMalePrefab = saved; break;
                    case "CHR_Villager_Female": registry.VillagerFemalePrefab = saved; break;
                    case "CHR_Buffalo": registry.BuffaloPrefab = saved; break;
                    case "CHR_Wolf": registry.WolfPrefab = saved; break;
                    case "CHR_Bandit": registry.BanditPrefab = saved; break;
                }

                report.BoundCharacters++;
                report.BoundPaths.Add(outPrefabPath);
            }
        }

        private static void BindEnvironmentFolder(
            string artRoot,
            string prefabOut,
            VisualRegistrySO registry,
            BlenderBindReport report)
        {
            List<string> assetPaths = CollectSupportedAssetPaths(artRoot + "/Environment");
            if (assetPaths.Count == 0) return;

            string outCategoryDir = prefabOut + "/Environment";
            EnsureFolder(outCategoryDir);

            for (int i = 0; i < assetPaths.Count; i++)
            {
                string srcPath = assetPaths[i];
                string stem = Path.GetFileNameWithoutExtension(srcPath);
                if (!TryParseNodeFileName(stem, out WorldNodeType nodeType))
                {
                    report.Warnings.Add($"Skipped unrecognized environment filename '{stem}' ({srcPath}). Expected ENV_<WorldNodeType>.");
                    continue;
                }

                var srcGo = AssetDatabase.LoadAssetAtPath<GameObject>(srcPath);
                if (srcGo == null)
                {
                    report.Warnings.Add($"Could not load GameObject from '{srcPath}'.");
                    continue;
                }

                string outPrefabPath = $"{outCategoryDir}/{stem}.prefab";
                GameObject saved = SaveCleanPrefab(srcGo, stem, outPrefabPath, attachAnimatorBridge: false, report);
                if (saved == null) continue;

                UpsertNodeOverride(registry, nodeType, saved);
                report.BoundNodes++;
                report.BoundPaths.Add(outPrefabPath);
            }
        }

        private static void BindPropsFolder(
            string artRoot,
            string prefabOut,
            VisualRegistrySO registry,
            BlenderBindReport report)
        {
            List<string> assetPaths = CollectSupportedAssetPaths(artRoot + "/Props");
            if (assetPaths.Count == 0) return;

            string outCategoryDir = prefabOut + "/Props";
            EnsureFolder(outCategoryDir);

            for (int i = 0; i < assetPaths.Count; i++)
            {
                string srcPath = assetPaths[i];
                string stem = Path.GetFileNameWithoutExtension(srcPath);
                if (stem != "PRP_TradeBoat" && stem != "PRP_RiverLantern")
                {
                    report.Warnings.Add($"Skipped unrecognized prop filename '{stem}' ({srcPath}). Expected PRP_TradeBoat or PRP_RiverLantern.");
                    continue;
                }

                var srcGo = AssetDatabase.LoadAssetAtPath<GameObject>(srcPath);
                if (srcGo == null)
                {
                    report.Warnings.Add($"Could not load GameObject from '{srcPath}'.");
                    continue;
                }

                string outPrefabPath = $"{outCategoryDir}/{stem}.prefab";
                GameObject saved = SaveCleanPrefab(srcGo, stem, outPrefabPath, attachAnimatorBridge: false, report);
                if (saved == null) continue;

                if (stem == "PRP_TradeBoat") registry.TradeBoatPrefab = saved;
                else if (stem == "PRP_RiverLantern") registry.RiverLanternPrefab = saved;

                report.BoundProps++;
                report.BoundPaths.Add(outPrefabPath);
            }
        }

        // ==================== PARSERS & PREFAB SAVER ====================

        private static bool TryParseBuildingFileName(string stem, out BuildingType type, out int stage)
        {
            type = default;
            stage = 2;

            if (string.IsNullOrEmpty(stem) || !stem.StartsWith("BLD_", StringComparison.Ordinal))
                return false;

            string body = stem.Substring(4);
            if (body.EndsWith("_Stage0", StringComparison.Ordinal))
            {
                stage = 0;
                body = body.Substring(0, body.Length - 7);
            }
            else if (body.EndsWith("_Stage1", StringComparison.Ordinal))
            {
                stage = 1;
                body = body.Substring(0, body.Length - 7);
            }
            else if (body.EndsWith("_Stage2", StringComparison.Ordinal))
            {
                stage = 2;
                body = body.Substring(0, body.Length - 7);
            }

            if (string.IsNullOrEmpty(body) || int.TryParse(body, out _))
                return false;

            return Enum.TryParse(body, ignoreCase: false, out type) && Enum.IsDefined(typeof(BuildingType), type);
        }

        private static bool TryParseNodeFileName(string stem, out WorldNodeType nodeType)
        {
            nodeType = default;
            if (string.IsNullOrEmpty(stem) || !stem.StartsWith("ENV_", StringComparison.Ordinal))
                return false;

            string body = stem.Substring(4);
            if (string.IsNullOrEmpty(body) || int.TryParse(body, out _))
                return false;

            return Enum.TryParse(body, ignoreCase: false, out nodeType) && Enum.IsDefined(typeof(WorldNodeType), nodeType);
        }

        private static GameObject SaveCleanPrefab(
            GameObject sourceAsset,
            string prefabName,
            string outPrefabPath,
            bool attachAnimatorBridge,
            BlenderBindReport report)
        {
            GameObject tempInstance = null;
            try
            {
                tempInstance = UnityEngine.Object.Instantiate(sourceAsset);
                tempInstance.name = prefabName;

                if (attachAnimatorBridge)
                {
                    var bridge = tempInstance.GetComponent<VillagerAnimatorBridge>()
                        ?? tempInstance.GetComponentInChildren<VillagerAnimatorBridge>(true);
                    if (bridge == null)
                        bridge = tempInstance.AddComponent<VillagerAnimatorBridge>();
                    bridge.InitializeSockets();
                }

                string dir = Path.GetDirectoryName(outPrefabPath)?.Replace("\\", "/");
                if (!string.IsNullOrEmpty(dir))
                    EnsureFolder(dir);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempInstance, outPrefabPath, out bool success);
                if (!success || savedPrefab == null)
                {
                    report.Warnings.Add($"PrefabUtility.SaveAsPrefabAsset failed for '{outPrefabPath}'.");
                    return null;
                }
                return savedPrefab;
            }
            catch (Exception ex)
            {
                report.Warnings.Add($"Exception saving prefab '{outPrefabPath}': {ex.Message}");
                return null;
            }
            finally
            {
                if (tempInstance != null)
                    UnityEngine.Object.DestroyImmediate(tempInstance);
            }
        }

        private static void UpsertBuildingOverride(VisualRegistrySO registry, BuildingType type, int stage, GameObject prefab)
        {
            if (registry.BuildingOverrides == null)
                registry.BuildingOverrides = new List<BuildingPrefabOverride>();

            int foundIdx = -1;
            for (int i = 0; i < registry.BuildingOverrides.Count; i++)
            {
                if (registry.BuildingOverrides[i].Type == type)
                {
                    foundIdx = i;
                    break;
                }
            }

            BuildingPrefabOverride entry = foundIdx >= 0
                ? registry.BuildingOverrides[foundIdx]
                : new BuildingPrefabOverride { Type = type };

            if (stage <= 0) entry.SitePrefab = prefab;
            else if (stage == 1) entry.FramePrefab = prefab;
            else entry.FinishedPrefab = prefab;

            if (foundIdx >= 0) registry.BuildingOverrides[foundIdx] = entry;
            else registry.BuildingOverrides.Add(entry);
        }

        private static void UpsertNodeOverride(VisualRegistrySO registry, WorldNodeType type, GameObject prefab)
        {
            if (registry.ResourceNodeOverrides == null)
                registry.ResourceNodeOverrides = new List<NodePrefabOverride>();

            int foundIdx = -1;
            for (int i = 0; i < registry.ResourceNodeOverrides.Count; i++)
            {
                if (registry.ResourceNodeOverrides[i].Type == type)
                {
                    foundIdx = i;
                    break;
                }
            }

            var entry = new NodePrefabOverride { Type = type, Prefab = prefab };
            if (foundIdx >= 0) registry.ResourceNodeOverrides[foundIdx] = entry;
            else registry.ResourceNodeOverrides.Add(entry);
        }

        // ==================== AUDIT HELPERS ====================

        private static void AuditPrefab(
            GameObject prefab,
            string label,
            List<BlenderAuditIssue> issues,
            bool isBuilding,
            BuildingType buildingType)
        {
            if (prefab == null) return;

            var meshFilters = prefab.GetComponentsInChildren<MeshFilter>(true);
            var skinnedRenderers = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var allRenderers = prefab.GetComponentsInChildren<Renderer>(true);

            if (allRenderers.Length == 0)
            {
                issues.Add(new BlenderAuditIssue
                {
                    AssetName = label,
                    Message = "Prefab contains no Renderer components.",
                    IsError = true
                });
            }

            bool hasBounds = false;
            Bounds combinedBounds = default;

            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf.sharedMesh == null)
                {
                    issues.Add(new BlenderAuditIssue
                    {
                        AssetName = label,
                        Message = $"MeshFilter on '{mf.name}' has null sharedMesh.",
                        IsError = true
                    });
                    continue;
                }

                EncapsulateLocalBounds(prefab.transform, mf.transform, mf.sharedMesh.bounds, ref hasBounds, ref combinedBounds);
            }

            for (int i = 0; i < skinnedRenderers.Length; i++)
            {
                var smr = skinnedRenderers[i];
                if (smr.sharedMesh == null)
                {
                    issues.Add(new BlenderAuditIssue
                    {
                        AssetName = label,
                        Message = $"SkinnedMeshRenderer on '{smr.name}' has null sharedMesh.",
                        IsError = true
                    });
                    continue;
                }

                EncapsulateLocalBounds(prefab.transform, smr.transform, smr.sharedMesh.bounds, ref hasBounds, ref combinedBounds);
            }

            for (int i = 0; i < allRenderers.Length; i++)
            {
                var r = allRenderers[i];
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    issues.Add(new BlenderAuditIssue
                    {
                        AssetName = label,
                        Message = $"Renderer on '{r.name}' has no materials assigned.",
                        IsError = true
                    });
                    continue;
                }

                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null)
                    {
                        issues.Add(new BlenderAuditIssue
                        {
                            AssetName = label,
                            Message = $"Renderer on '{r.name}' has a null material at slot {m}.",
                            IsError = true
                        });
                    }
                    else if (mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
                    {
                        issues.Add(new BlenderAuditIssue
                        {
                            AssetName = label,
                            Message = $"Renderer on '{r.name}' uses invalid/pink error shader ('{mat.shader?.name ?? "null"}') at slot {m}.",
                            IsError = true
                        });
                    }
                }
            }

            if (isBuilding && hasBounds && BuildingCatalog.TryGet(buildingType, out var def))
            {
                bool isBridgeOrDock =
                    buildingType == BuildingType.WoodenBridge ||
                    buildingType == BuildingType.FishingDock ||
                    buildingType == BuildingType.RiverTradeDock;

                float minAllowedY = isBridgeOrDock ? -2.4f : -0.25f;
                const float maxAllowedY = 0.25f;

                if (combinedBounds.min.y < minAllowedY || combinedBounds.min.y > maxAllowedY)
                {
                    issues.Add(new BlenderAuditIssue
                    {
                        AssetName = label,
                        Message = $"Combined renderer bounds.min.y ({combinedBounds.min.y:F2}m) outside allowed [{minAllowedY:F2}m, +{maxAllowedY:F2}m]. Check Blender pivot (Z=0).",
                        IsError = false
                    });
                }

                float maxFootprintExtent = def.FootprintRadius * 1.35f;
                float maxAllowedX = maxFootprintExtent;
                float maxAllowedZ = buildingType == BuildingType.WoodenBridge
                    ? Mathf.Max(maxFootprintExtent, 5.5f)
                    : maxFootprintExtent;

                if (combinedBounds.extents.x > maxAllowedX || combinedBounds.extents.z > maxAllowedZ)
                {
                    issues.Add(new BlenderAuditIssue
                    {
                        AssetName = label,
                        Message = $"Combined XZ half-extents ({combinedBounds.extents.x:F2}m x {combinedBounds.extents.z:F2}m) exceed allowed ({maxAllowedX:F2}m x {maxAllowedZ:F2}m for FootprintRadius={def.FootprintRadius:F1}m).",
                        IsError = false
                    });
                }
            }
        }

        private static void EncapsulateLocalBounds(
            Transform prefabRoot,
            Transform meshTransform,
            Bounds meshBounds,
            ref bool hasBounds,
            ref Bounds combinedBounds)
        {
            Matrix4x4 mat = ComputeTransformMatrixInPrefabSpace(prefabRoot, meshTransform);
            Vector3 bMin = meshBounds.min;
            Vector3 bMax = meshBounds.max;

            for (int ix = 0; ix < 2; ix++)
            {
                float x = ix == 0 ? bMin.x : bMax.x;
                for (int iy = 0; iy < 2; iy++)
                {
                    float y = iy == 0 ? bMin.y : bMax.y;
                    for (int iz = 0; iz < 2; iz++)
                    {
                        float z = iz == 0 ? bMin.z : bMax.z;
                        Vector3 pt = mat.MultiplyPoint3x4(new Vector3(x, y, z));
                        if (!hasBounds)
                        {
                            combinedBounds = new Bounds(pt, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            combinedBounds.Encapsulate(pt);
                        }
                    }
                }
            }
        }

        private static Matrix4x4 ComputeTransformMatrixInPrefabSpace(Transform prefabRoot, Transform node)
        {
            Matrix4x4 m = Matrix4x4.identity;
            Transform cur = node;
            while (cur != null && cur != prefabRoot)
            {
                m = Matrix4x4.TRS(cur.localPosition, cur.localRotation, cur.localScale) * m;
                cur = cur.parent;
            }
            if (prefabRoot != null)
            {
                m = Matrix4x4.TRS(prefabRoot.localPosition, prefabRoot.localRotation, prefabRoot.localScale) * m;
            }
            return m;
        }

        // ==================== PATH & IO HELPERS ====================

        private static List<string> CollectSupportedAssetPaths(string categoryAssetDir)
        {
            var results = new List<string>();
            string diskDir = ToDiskPath(categoryAssetDir);
            if (!Directory.Exists(diskDir))
                return results;

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace("\\", "/");
            if (!projectRoot.EndsWith("/", StringComparison.Ordinal))
                projectRoot += "/";

            string[] files = Directory.GetFiles(diskDir, "*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                string ext = Path.GetExtension(file);
                if (!SupportedExtensions.Contains(ext))
                    continue;

                string fullNorm = Path.GetFullPath(file).Replace("\\", "/");
                if (fullNorm.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase))
                {
                    string relAssetPath = fullNorm.Substring(projectRoot.Length);
                    results.Add(relAssetPath);
                }
            }

            return results;
        }

        private static string NormalizeAssetPath(string path)
        {
            return path.Replace("\\", "/").TrimEnd('/');
        }

        private static string ToDiskPath(string assetPath)
        {
            string norm = NormalizeAssetPath(assetPath);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.Combine(projectRoot, norm.Replace("/", Path.DirectorySeparatorChar.ToString()));
        }

        private static void EnsureFolder(string assetPath)
        {
            string norm = NormalizeAssetPath(assetPath);
            if (string.IsNullOrEmpty(norm) || AssetDatabase.IsValidFolder(norm))
                return;

            string parent = Path.GetDirectoryName(norm)?.Replace("\\", "/");
            string folderName = Path.GetFileName(norm);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);

            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(folderName))
                AssetDatabase.CreateFolder(parent, folderName);
        }

        private static string BuildReadmeText()
        {
            return
@"Where Kingdoms Grow — Lang Co Viet Nam (Phase 4 Blender Asset Drop-In Guide)
=============================================================================
Full frozen specification: Docs/BLENDER_ASSET_SPEC.md

1. Global Blender Export Settings:
   - Metric units (1m = 1 Unity unit), Origin/Pivot at bottom center (0, 0, 0).
   - Front facing -Y in Blender (+Z Forward in Unity), Apply All Transforms (Ctrl+A).
   - Supported drop-in formats: .fbx, .glb, .gltf, .prefab.

2. Folder & Exact Filename Conventions:
   - Buildings/   : BLD_<BuildingType>_Stage2.fbx  (optional: _Stage0, _Stage1; BLD_<BuildingType> = Stage2)
                    25 types: Campfire, ThatchHut, TileHouse, WoodcutterCamp, ForagerHut, FishingDock,
                    Storehouse, FirewoodYard, VillageWell, RicePaddy, Sawmill, StoneQuarry, RiceMill,
                    BambooPalisade, CommunalHouse, VillageKitchen, TeaHouse, Watchtower, Blacksmith,
                    TailorWorkshop, VillageMarket, WoodenBridge, VillageGate, BuffaloBarn, RiverTradeDock.
   - Characters/  : CHR_Villager_Male, CHR_Villager_Female, CHR_Buffalo, CHR_Wolf, CHR_Bandit
   - Environment/ : ENV_TimberTree, ENV_BambooGrove, ENV_BerryBush, ENV_StoneBoulder, ENV_IronVein
   - Props/       : PRP_TradeBoat, PRP_RiverLantern
   - Textures/    : Shared URP palette textures (e.g., T_LangCo_Palette.png).

3. Optional Empty Sockets (auto-wired by Unity):
   - Socket_Lantern, Socket_Smoke, RiceStalks (or CropLayer), Socket_Carry, Socket_Weapon, Socket_Cargo.

4. Auto-Bind & Audit in Unity Editor:
   - Menu: Where Kingdoms Grow -> Bind Blender Assets (.fbx -> VisualRegistry)
   - Menu: Where Kingdoms Grow -> Audit VisualRegistry Assets
";
        }
    }
}
