using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace GradebookApp.Services
{
    public sealed class AtlasSyncSummary
    {
        public int RegionsFrozen { get; set; }
        public int OrderIndexesSynced { get; set; }
        public int CatalogUpserted { get; set; }
        public int CatalogDeleted { get; set; }
        public int PdfsUploaded { get; set; }
        public int PdfsStorageDeleted { get; set; }
        public int AttemptsPulled { get; set; }
        public int StatesPulled { get; set; }
        public int FrozenStatesPushed { get; set; }
        public int RankingSettingsSynced { get; set; }
        public int WeeklySnapshotsPulled { get; set; }
        public int RetakeReconsGenerated { get; set; }
        public int RetakeReconsSynced { get; set; }
        public int MarginHeatmapRowsPulled { get; set; }
        public int TelemetryFlagsPulled { get; set; }
        public int Stage2RecordsSynced { get; set; }
        public int ExpeditionsSynced { get; set; }
        public int ArenaSessionsPulled { get; set; }
        public int DuplicateRegionsCleaned { get; set; }

        public override string ToString() =>
            $"Atlas sync: kolejność Rozkładu ({OrderIndexesSynced}), oczyszczone duplikaty ({DuplicateRegionsCleaned}), katalog (+{CatalogUpserted}/-{CatalogDeleted}), PDF Storage (↑{PdfsUploaded}/-{PdfsStorageDeleted}), podejścia (↓{AttemptsPulled}), " +
            $"stany kompetencji (↓{StatesPulled}/zamrożenia ↑{FrozenStatesPushed}), RODO ({RankingSettingsSynced}), snapshoty (↓{WeeklySnapshotsPulled}), " +
            $"Rekonesans (gen. {RetakeReconsGenerated}/sync {RetakeReconsSynced}), Heatmapa (↓{MarginHeatmapRowsPulled}), flagi (↓{TelemetryFlagsPulled}), " +
            $"Ekspedycje (↑{ExpeditionsSynced}), Arena Bossa (↓{ArenaSessionsPulled}).";
    }

    /// <summary>
    /// Silnik synchronizacji modułu "Kartografia Wiedzy / Atlas" z jasnym podziałem Single Source of Truth:
    /// - GradebookApp (SQLite) -> Supabase: katalog nauczycielski, tagi M:N, polityka RODO klasy i zamrażanie działów (IsFrozen).
    /// - Supabase / MatApp API -> GradebookApp: postęp uczniów (podejścia, stany 0-5, medale, SRS, wybory RODO ucznia, tygodniowe snapshoty).
    /// </summary>
    public class CloudAtlasSyncService
    {
        public const string AtlasPdfBucketName = "atlas-pdfs";

        private readonly Supabase.Client _client;
        private bool _pdfBucketChecked;

        public CloudAtlasSyncService(Supabase.Client client)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
        }

        public async Task<AtlasSyncSummary> SyncAllAsync()
        {
            var summary = new AtlasSyncSummary();

            using var db = new AppDbContext();
            using var atlasData = new AtlasDataService(db, ownsContext: false);

            // 0. Jednorazowe bezpieczne czyszczenie pustych duplikatów UnitRegion, synchronizacja OrderIndex 1:1 z Rozkładem,
            //    ocena zamrożeń działów oraz wygenerowanie Rekonesansów Poprawkowych z prac pisemnych
            summary.DuplicateRegionsCleaned = atlasData.CleanupEmptyDuplicateUnitRegions();
            summary.OrderIndexesSynced = atlasData.SyncOrderIndexesFromCurriculumNodes();
            var (regionsFrozen, _) = atlasData.EvaluateAndFreezeDueRegions();
            summary.RegionsFrozen = regionsFrozen;
            summary.RetakeReconsGenerated = atlasData.GenerateOrRefreshRetakeReconsFromWrittenWorks();

            // 1. Katalog nauczycielski + polityka RODO klas + wyjątki ścieżki (GradebookApp -> Supabase)
            await SyncCatalogPushAsync(db, summary);

            // 2. Postęp uczniów (Supabase/MatApp API = jedyne źródło prawdy -> PULL do GradebookApp,
            //    z propagacją zamrożenia IsFrozen z GradebookApp -> Supabase)
            await PullStudentAttemptsAsync(db, summary);
            await SyncStudentCompetencyStatesPullWithFreezePushAsync(db, summary);
            await PullStudentRankingSettingsAsync(db, summary);
            await PullWeeklyProgressSnapshotsAsync(db, summary);

            // 3. Etap 2: Żar, Bestiariusz, Margines, Rekonesans Poprawkowy, Telemetria Anty-AI
            await SyncStage2DataAsync(db, summary);

            // 4. Etap 3: Ekspedycje Klasowe Co-op (PUSH + podgląd postępu) oraz Arena Bossa (PULL)
            await SyncStage3DataAsync(db, summary);

            return summary;
        }

        // =====================================================================
        // 1. PUSH KATALOGU NAUCZYCIELSKIEGO (GradebookApp -> Supabase)
        // =====================================================================

        private async Task SyncCatalogPushAsync(AppDbContext db, AtlasSyncSummary summary)
        {
            var localRegions = db.UnitRegions
                .Include(u => u.SchoolClass)
                .Include(u => u.SummaryWrittenWork)
                .ToList();
            var localChapters = db.ChapterZones.Include(c => c.UnitRegion).ToList();
            var localTopics = db.TopicOutposts.Include(t => t.ChapterZone).ToList();
            var localCompetencies = db.Competencies.Include(c => c.TopicOutpost).ToList();
            var localTaskLinks = db.WrittenWorkTaskCompetencies
                .Include(x => x.WrittenWorkTask)
                .Include(x => x.Competency)
                .ToList();
            var localPdfs = db.PdfMaterials
                .Include(p => p.UnitRegion)
                .Include(p => p.ChapterZone)
                .Include(p => p.TopicOutpost)
                .Include(p => p.Competency)
                .Include(p => p.SchoolClass)
                .Include(p => p.TopicFile)
                .ToList();
            var localMissions = db.Missions
                .Include(m => m.TopicOutpost)
                .Include(m => m.Competency)
                .Include(m => m.PdfMaterial)
                .ToList();
            var localMissionTasks = db.MissionTasks.Include(t => t.Mission).ToList();
            var localClassRanking = db.ClassRankingSettings.Include(x => x.SchoolClass).ToList();

            // 1.1. UnitRegions
            var cloudRegions = localRegions.Select(u => new CloudAtlasUnitRegion
            {
                Id = u.SyncId,
                LocalId = u.Id,
                Name = u.Name,
                Description = u.Description,
                OrderIndex = u.OrderIndex,
                IconKey = u.IconKey,
                ColorHex = u.ColorHex,
                ClassName = u.SchoolClass?.Name,
                CurriculumNodeLocalId = u.CurriculumNodeId,
                SummaryCloudWorkId = u.SummaryWrittenWorkId,
                SummaryWorkDateWritten = ToUtc(u.SummaryWrittenWork?.DateWritten),
                FreezeAtDate = ToUtc(u.FreezeAtDate),
                IsFrozen = u.IsFrozen,
                EnforceLinearOrder = u.EnforceLinearOrder,
                CreatedAt = ToUtc(u.CreatedAt),
                UpdatedAt = ToUtc(u.UpdatedAt)
            }).ToList();
            if (cloudRegions.Any())
            {
                await _client.From<CloudAtlasUnitRegion>().Upsert(cloudRegions);
                summary.CatalogUpserted += cloudRegions.Count;
            }

            // 1.2. ChapterZones
            var cloudChapters = localChapters.Select(c => new CloudAtlasChapterZone
            {
                Id = c.SyncId,
                LocalId = c.Id,
                UnitRegionId = c.UnitRegion.SyncId,
                Name = c.Name,
                Description = c.Description,
                OrderIndex = c.OrderIndex,
                CurriculumNodeLocalId = c.CurriculumNodeId,
                EnforceLinearOrder = c.EnforceLinearOrder,
                CreatedAt = ToUtc(c.CreatedAt),
                UpdatedAt = ToUtc(c.UpdatedAt)
            }).ToList();
            if (cloudChapters.Any())
            {
                await _client.From<CloudAtlasChapterZone>().Upsert(cloudChapters);
                summary.CatalogUpserted += cloudChapters.Count;
            }

            // 1.3. TopicOutposts
            var cloudTopics = localTopics.Select(t => new CloudAtlasTopicOutpost
            {
                Id = t.SyncId,
                LocalId = t.Id,
                ChapterZoneId = t.ChapterZone.SyncId,
                Name = t.Name,
                Description = t.Description,
                OrderIndex = t.OrderIndex,
                EstimatedMinutes = t.EstimatedMinutes,
                CurriculumNodeLocalId = t.CurriculumNodeId,
                CreatedAt = ToUtc(t.CreatedAt),
                UpdatedAt = ToUtc(t.UpdatedAt)
            }).ToList();
            if (cloudTopics.Any())
            {
                await _client.From<CloudAtlasTopicOutpost>().Upsert(cloudTopics);
                summary.CatalogUpserted += cloudTopics.Count;
            }

            // 1.4. Competencies (uzgadniamy SyncId po unikalnym polu code, aby stara baza SQLite nie powodowała 23505)
            bool syncIdsReconciled = false;
            var remoteCompRes = await _client.From<CloudAtlasCompetency>().Get();
            var remoteCompByCode = (remoteCompRes.Models ?? new List<CloudAtlasCompetency>())
                .Where(r => !string.IsNullOrWhiteSpace(r.Code))
                .GroupBy(r => r.Code.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var usedLocalCompSyncIds = localCompetencies.Select(c => c.SyncId).ToHashSet();
            foreach (var c in localCompetencies)
            {
                if (string.IsNullOrWhiteSpace(c.Code)) continue;
                if (remoteCompByCode.TryGetValue(c.Code.Trim(), out var remoteComp) && remoteComp.Id != c.SyncId)
                {
                    if (!usedLocalCompSyncIds.Contains(remoteComp.Id))
                    {
                        usedLocalCompSyncIds.Remove(c.SyncId);
                        c.SyncId = remoteComp.Id;
                        usedLocalCompSyncIds.Add(c.SyncId);
                        syncIdsReconciled = true;
                    }
                    else
                    {
                        await _client.From<CloudAtlasCompetency>().Where(x => x.Id == remoteComp.Id).Delete();
                    }
                }
            }
            if (syncIdsReconciled)
            {
                db.SaveChanges();
                syncIdsReconciled = false;
            }

            var cloudCompetencies = localCompetencies
                .GroupBy(c => (c.Code ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.OrderByDescending(x => x.UpdatedAt).First())
                .Select(c => new CloudAtlasCompetency
                {
                    Id = c.SyncId,
                    LocalId = c.Id,
                    Code = c.Code,
                    Name = c.Name,
                    Description = c.Description,
                    TopicOutpostId = c.TopicOutpost.SyncId,
                    DifficultyLevel = (int)c.DifficultyLevel,
                    IsExamPriority = c.IsExamPriority,
                    CreatedAt = ToUtc(c.CreatedAt),
                    UpdatedAt = ToUtc(c.UpdatedAt)
                }).ToList();
            if (cloudCompetencies.Any())
            {
                await _client.From<CloudAtlasCompetency>().Upsert(cloudCompetencies);
                summary.CatalogUpserted += cloudCompetencies.Count;
            }

            // 1.5. WrittenWorkTaskCompetencies (M:N, unikalne po (cloud_task_id, competency_id))
            var remoteTaskLinksRes = await _client.From<CloudAtlasWrittenWorkTaskCompetency>().Get();
            var remoteTaskLinkByKey = (remoteTaskLinksRes.Models ?? new List<CloudAtlasWrittenWorkTaskCompetency>())
                .GroupBy(r => (r.CloudTaskId, r.CompetencyId))
                .ToDictionary(g => g.Key, g => g.First());

            var usedLocalLinkSyncIds = localTaskLinks.Select(x => x.SyncId).ToHashSet();
            foreach (var link in localTaskLinks)
            {
                var key = ((long)link.WrittenWorkTaskId, link.Competency.SyncId);
                if (remoteTaskLinkByKey.TryGetValue(key, out var remoteLink) && remoteLink.Id != link.SyncId)
                {
                    if (!usedLocalLinkSyncIds.Contains(remoteLink.Id))
                    {
                        usedLocalLinkSyncIds.Remove(link.SyncId);
                        link.SyncId = remoteLink.Id;
                        usedLocalLinkSyncIds.Add(link.SyncId);
                        syncIdsReconciled = true;
                    }
                    else
                    {
                        await _client.From<CloudAtlasWrittenWorkTaskCompetency>().Where(x => x.Id == remoteLink.Id).Delete();
                    }
                }
            }
            if (syncIdsReconciled)
            {
                db.SaveChanges();
                syncIdsReconciled = false;
            }

            var cloudTaskLinks = localTaskLinks
                .GroupBy(x => (x.WrittenWorkTaskId, x.Competency.SyncId))
                .Select(g => g.OrderByDescending(i => i.UpdatedAt).First())
                .Select(x => new CloudAtlasWrittenWorkTaskCompetency
                {
                    Id = x.SyncId,
                    LocalId = x.Id,
                    CloudTaskId = x.WrittenWorkTaskId,
                    CloudWorkId = x.WrittenWorkTask?.WrittenWorkId,
                    CompetencyId = x.Competency.SyncId,
                    DifficultyLevel = x.DifficultyLevel.HasValue ? (int)x.DifficultyLevel.Value : null,
                    IsPrimary = x.IsPrimary,
                    UpdatedAt = ToUtc(x.UpdatedAt)
                }).ToList();
            if (cloudTaskLinks.Any())
            {
                await _client.From<CloudAtlasWrittenWorkTaskCompetency>().Upsert(cloudTaskLinks);
                summary.CatalogUpserted += cloudTaskLinks.Count;
            }

            // 1.6. PdfMaterials — najpierw wgrywamy lokalne pliki .pdf do Supabase Storage (atlas-pdfs)
            await EnsurePdfMaterialsUploadedToStorageAsync(db, localPdfs, summary);

            var cloudPdfs = localPdfs.Select(p => new CloudAtlasPdfMaterial
            {
                Id = p.SyncId,
                LocalId = p.Id,
                Title = p.Title,
                FileName = p.FileName,
                CloudStorageUrl = p.CloudStorageUrl,
                PageCount = p.PageCount,
                UnitRegionId = p.UnitRegion?.SyncId,
                ChapterZoneId = p.ChapterZone?.SyncId,
                TopicOutpostId = p.TopicOutpost?.SyncId,
                CompetencyId = p.Competency?.SyncId,
                ClassName = p.SchoolClass?.Name,
                IsPublished = p.IsPublished,
                CreatedAt = ToUtc(p.CreatedAt),
                UpdatedAt = ToUtc(p.UpdatedAt)
            }).ToList();
            if (cloudPdfs.Any())
            {
                await _client.From<CloudAtlasPdfMaterial>().Upsert(cloudPdfs);
                summary.CatalogUpserted += cloudPdfs.Count;
            }

            // 1.7. Missions
            var cloudMissions = localMissions.Select(m => new CloudAtlasMission
            {
                Id = m.SyncId,
                LocalId = m.Id,
                Title = m.Title,
                Description = m.Description,
                MissionType = (int)m.MissionType,
                DifficultyLevel = (int)m.DifficultyLevel,
                TopicOutpostId = m.TopicOutpost.SyncId,
                CompetencyId = m.Competency.SyncId,
                PdfMaterialId = m.PdfMaterial?.SyncId,
                PageFrom = m.PageFrom,
                PageTo = m.PageTo,
                IsOnExam = m.IsOnExam,
                OrderIndex = m.OrderIndex,
                IsPublished = m.IsPublished,
                CreatedAt = ToUtc(m.CreatedAt),
                UpdatedAt = ToUtc(m.UpdatedAt)
            }).ToList();
            if (cloudMissions.Any())
            {
                await _client.From<CloudAtlasMission>().Upsert(cloudMissions);
                summary.CatalogUpserted += cloudMissions.Count;
            }

            // 1.8. MissionTasks
            var cloudMissionTasks = localMissionTasks.Select(t => new CloudAtlasMissionTask
            {
                Id = t.SyncId,
                LocalId = t.Id,
                MissionId = t.Mission.SyncId,
                OrderIndex = t.OrderIndex,
                TaskFormat = (int)t.TaskFormat,
                Prompt = t.Prompt,
                PdfTaskReference = t.PdfTaskReference,
                ExpectedAnswer = t.ExpectedAnswer,
                NumericTolerance = t.NumericTolerance,
                PayloadJson = ToPostgrestJsonObject(t.PayloadJson),
                HintLevel1Direction = t.HintLevel1_Direction,
                HintLevel2FormulaOrStep = t.HintLevel2_FormulaOrStep,
                HintLevel3WorkedExample = t.HintLevel3_WorkedExample,
                MicroCheckJson = ToPostgrestJsonObject(t.MicroCheckJson),
                MaxPoints = t.MaxPoints,
                CreatedAt = ToUtc(t.CreatedAt),
                UpdatedAt = ToUtc(t.UpdatedAt)
            }).ToList();
            if (cloudMissionTasks.Any())
            {
                await _client.From<CloudAtlasMissionTask>().Upsert(cloudMissionTasks);
                summary.CatalogUpserted += cloudMissionTasks.Count;
            }

            // 1.9. ClassRankingSettings (RODO policy per klasa — unikalne po class_name)
            var remoteClassRankingRes = await _client.From<CloudAtlasClassRankingSettings>().Get();
            var remoteRankingByClass = (remoteClassRankingRes.Models ?? new List<CloudAtlasClassRankingSettings>())
                .Where(r => !string.IsNullOrWhiteSpace(r.ClassName))
                .GroupBy(r => r.ClassName.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var dedupedLocalClassRanking = localClassRanking
                .Where(x => x.SchoolClass != null && !string.IsNullOrWhiteSpace(x.SchoolClass.Name))
                .GroupBy(x => x.SchoolClass.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.OrderByDescending(i => i.UpdatedAt).First())
                .ToList();

            var usedRankingSyncIds = dedupedLocalClassRanking.Select(x => x.SyncId).ToHashSet();
            foreach (var item in dedupedLocalClassRanking)
            {
                string key = item.SchoolClass.Name.Trim();
                if (remoteRankingByClass.TryGetValue(key, out var remoteRow) && remoteRow.Id != item.SyncId)
                {
                    if (!usedRankingSyncIds.Contains(remoteRow.Id))
                    {
                        usedRankingSyncIds.Remove(item.SyncId);
                        item.SyncId = remoteRow.Id;
                        usedRankingSyncIds.Add(item.SyncId);
                        syncIdsReconciled = true;
                    }
                    else
                    {
                        await _client.From<CloudAtlasClassRankingSettings>().Where(x => x.Id == remoteRow.Id).Delete();
                    }
                }
            }
            if (syncIdsReconciled)
            {
                db.SaveChanges();
            }

            var cloudClassRanking = dedupedLocalClassRanking
                .Select(x => new CloudAtlasClassRankingSettings
                {
                    Id = x.SyncId,
                    LocalId = x.Id,
                    ClassName = x.SchoolClass.Name.Trim(),
                    AllowedPrivacyMode = (int)x.AllowedPrivacyMode,
                    IsRankingEnabled = x.IsRankingEnabled,
                    UpdatedAt = ToUtc(x.UpdatedAt)
                }).ToList();
            if (cloudClassRanking.Any())
            {
                await _client.From<CloudAtlasClassRankingSettings>().Upsert(cloudClassRanking);
                summary.RankingSettingsSynced += cloudClassRanking.Count;
            }

            // 1.10. Usuwanie z chmury rekordów katalogowych usuniętych przez nauczyciela (od liści do korzeni)
            summary.CatalogDeleted += await DeleteOrphansAsync<CloudAtlasMissionTask>(localMissionTasks.Select(x => x.SyncId).ToHashSet());
            summary.CatalogDeleted += await DeleteOrphansAsync<CloudAtlasMission>(localMissions.Select(x => x.SyncId).ToHashSet());
            summary.CatalogDeleted += await DeleteOrphanPdfMaterialsAsync(localPdfs.Select(x => x.SyncId).ToHashSet(), summary);
            summary.CatalogDeleted += await DeleteOrphansAsync<CloudAtlasWrittenWorkTaskCompetency>(localTaskLinks.Select(x => x.SyncId).ToHashSet());
            summary.CatalogDeleted += await DeleteOrphansAsync<CloudAtlasCompetency>(localCompetencies.Select(x => x.SyncId).ToHashSet());
            summary.CatalogDeleted += await DeleteOrphansAsync<CloudAtlasTopicOutpost>(localTopics.Select(x => x.SyncId).ToHashSet());
            summary.CatalogDeleted += await DeleteOrphansAsync<CloudAtlasChapterZone>(localChapters.Select(x => x.SyncId).ToHashSet());
            summary.CatalogDeleted += await DeleteOrphansAsync<CloudAtlasUnitRegion>(localRegions.Select(x => x.SyncId).ToHashSet());
        }

        private async Task EnsureAtlasPdfBucketExistsAsync()
        {
            if (_pdfBucketChecked) return;
            _pdfBucketChecked = true;
            try
            {
                var existing = await _client.Storage.GetBucket(AtlasPdfBucketName);
                if (existing != null) return;
            }
            catch
            {
                // Bucket może jeszcze nie istnieć — spróbujemy utworzyć go niżej
            }

            try
            {
                await _client.Storage.CreateBucket(AtlasPdfBucketName, new Supabase.Storage.BucketUpsertOptions
                {
                    Public = true,
                    FileSizeLimit = "50MB",
                    AllowedMimes = new List<string> { "application/pdf" }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Info przy weryfikacji bucketu '{AtlasPdfBucketName}': {ex.Message}");
            }
        }

        private static string BuildPdfStoragePath(Guid pdfSyncId) => $"materials/{pdfSyncId:D}.pdf";

        private static string ComputeShortSha256(byte[] data)
        {
            byte[] hash = SHA256.HashData(data);
            return Convert.ToHexString(hash).ToLowerInvariant()[..12];
        }

        private static string? ExtractStorageObjectPathFromUrl(string? cloudStorageUrl)
        {
            if (string.IsNullOrWhiteSpace(cloudStorageUrl)) return null;
            string clean = cloudStorageUrl.Split('#')[0].Split('?')[0].Trim();
            string marker = $"/{AtlasPdfBucketName}/";
            int idx = clean.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                string rel = clean[(idx + marker.Length)..].TrimStart('/');
                return string.IsNullOrWhiteSpace(rel) ? null : Uri.UnescapeDataString(rel);
            }
            if (!clean.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !clean.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return clean.TrimStart('/');
            }
            return null;
        }

        private async Task EnsurePdfMaterialsUploadedToStorageAsync(AppDbContext db, List<PdfMaterial> localPdfs, AtlasSyncSummary summary)
        {
            if (!localPdfs.Any()) return;

            bool anyLocalUpdated = false;
            var storageBucket = _client.Storage.From(AtlasPdfBucketName);

            foreach (var pdf in localPdfs)
            {
                string? resolvedPath = AtlasDataService.ResolveLocalPdfPath(pdf);
                if (string.IsNullOrWhiteSpace(resolvedPath) || !File.Exists(resolvedPath))
                {
                    continue;
                }

                try
                {
                    byte[] fileBytes = await File.ReadAllBytesAsync(resolvedPath);
                    if (fileBytes.Length == 0) continue;

                    string shortHash = ComputeShortSha256(fileBytes);
                    string storagePath = BuildPdfStoragePath(pdf.SyncId);

                    bool alreadyUpToDate =
                        !string.IsNullOrWhiteSpace(pdf.CloudStorageUrl) &&
                        pdf.CloudStorageUrl.Contains($"/{AtlasPdfBucketName}/", StringComparison.OrdinalIgnoreCase) &&
                        pdf.CloudStorageUrl.Contains($"v={shortHash}", StringComparison.OrdinalIgnoreCase);

                    if (!alreadyUpToDate)
                    {
                        await EnsureAtlasPdfBucketExistsAsync();

                        var uploadOptions = new Supabase.Storage.FileOptions
                        {
                            ContentType = "application/pdf",
                            CacheControl = "3600",
                            Upsert = true
                        };

                        await storageBucket.Upload(fileBytes, storagePath, uploadOptions);

                        string publicUrl = storageBucket.GetPublicUrl(storagePath);
                        string separator = publicUrl.Contains('?') ? "&" : "?";
                        pdf.CloudStorageUrl = $"{publicUrl}{separator}v={shortHash}";
                        pdf.UpdatedAt = DateTime.UtcNow;
                        anyLocalUpdated = true;
                        summary.PdfsUploaded++;
                    }

                    if (string.IsNullOrWhiteSpace(pdf.LocalFilePath) || !File.Exists(pdf.LocalFilePath))
                    {
                        pdf.LocalFilePath = resolvedPath;
                        anyLocalUpdated = true;
                    }

                    if (!pdf.PageCount.HasValue || pdf.PageCount.Value <= 0)
                    {
                        int? estimatedPages = AtlasDataService.EstimatePdfPageCount(fileBytes);
                        if (estimatedPages.HasValue)
                        {
                            pdf.PageCount = estimatedPages.Value;
                            pdf.UpdatedAt = DateTime.UtcNow;
                            anyLocalUpdated = true;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie uploadu PDF '{pdf.Title}' ({resolvedPath}): {ex.Message}");
                }
            }

            if (anyLocalUpdated)
            {
                db.SaveChanges();
            }
        }

        /// <summary>
        /// Usuwa binarny plik PDF powiązany z PdfMaterial z bucketu Supabase Storage (atlas-pdfs).
        /// </summary>
        public async Task<bool> DeletePdfFromStorageAsync(Guid pdfSyncId, string? cloudStorageUrl)
        {
            var candidatePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                BuildPdfStoragePath(pdfSyncId)
            };

            string? extracted = ExtractStorageObjectPathFromUrl(cloudStorageUrl);
            if (!string.IsNullOrWhiteSpace(extracted))
            {
                candidatePaths.Add(extracted);
            }

            try
            {
                await _client.Storage.From(AtlasPdfBucketName).Remove(candidatePaths.ToList());
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie usuwania pliku PDF z Storage ({pdfSyncId}): {ex.Message}");
                return false;
            }
        }

        private async Task<int> DeleteOrphanPdfMaterialsAsync(HashSet<Guid> localSyncIds, AtlasSyncSummary summary)
        {
            var remoteResponse = await _client.From<CloudAtlasPdfMaterial>().Get();
            var remoteModels = remoteResponse.Models;
            if (remoteModels == null || !remoteModels.Any()) return 0;

            int deleted = 0;
            foreach (var remote in remoteModels)
            {
                if (!localSyncIds.Contains(remote.Id))
                {
                    if (await DeletePdfFromStorageAsync(remote.Id, remote.CloudStorageUrl))
                    {
                        summary.PdfsStorageDeleted++;
                    }

                    await _client
                        .From<CloudAtlasPdfMaterial>()
                        .Filter("id", Supabase.Postgrest.Constants.Operator.Equals, remote.Id.ToString())
                        .Delete();
                    deleted++;
                }
            }
            return deleted;
        }

        private async Task<int> DeleteOrphansAsync<TCloud>(HashSet<Guid> localSyncIds) where TCloud : Supabase.Postgrest.Models.BaseModel, new()
        {
            var remoteResponse = await _client.From<TCloud>().Get();
            var remoteModels = remoteResponse.Models;
            if (remoteModels == null || !remoteModels.Any()) return 0;

            int deleted = 0;
            var idProp = typeof(TCloud).GetProperty("Id");
            if (idProp == null) return 0;

            foreach (var remote in remoteModels)
            {
                if (idProp.GetValue(remote) is Guid remoteId && !localSyncIds.Contains(remoteId))
                {
                    await _client
                        .From<TCloud>()
                        .Filter("id", Supabase.Postgrest.Constants.Operator.Equals, remoteId.ToString())
                        .Delete();
                    deleted++;
                }
            }
            return deleted;
        }

        // =====================================================================
        // 2. POBIERANIE POSTĘPU UCZNIÓW (SINGLE SOURCE OF TRUTH: SUPABASE -> SQLITE)
        // =====================================================================

        private async Task PullStudentAttemptsAsync(AppDbContext db, AtlasSyncSummary summary)
        {
            var studentLookup = BuildStudentLookup(db);
            var missionBySyncId = db.Missions.ToDictionary(m => m.SyncId, m => m.Id);
            var taskBySyncId = db.MissionTasks.ToDictionary(t => t.SyncId, t => t.Id);
            var localSyncIds = db.StudentTaskAttempts.Select(a => a.SyncId).ToHashSet();

            var remoteResponse = await _client.From<CloudAtlasStudentTaskAttempt>().Get();
            var remoteAttempts = remoteResponse.Models ?? new List<CloudAtlasStudentTaskAttempt>();

            foreach (var r in remoteAttempts)
            {
                if (localSyncIds.Contains(r.Id)) continue;
                if (!TryResolveStudent(studentLookup, r.ClassName, r.JournalNumber, out var student)) continue;
                if (!missionBySyncId.TryGetValue(r.MissionId, out int localMissionId)) continue;
                if (!taskBySyncId.TryGetValue(r.MissionTaskId, out int localTaskId)) continue;

                db.StudentTaskAttempts.Add(new StudentTaskAttempt
                {
                    SyncId = r.Id,
                    StudentId = student.Id,
                    MissionId = localMissionId,
                    MissionTaskId = localTaskId,
                    AttemptNumber = Math.Max(1, r.AttemptNumber),
                    SubmittedAnswerJson = FromPostgrestJsonObject(r.SubmittedAnswerJson),
                    IsCorrect = r.IsCorrect,
                    Score = r.Score,
                    LanternLevelUsed = Math.Clamp(r.LanternLevelUsed, 0, 3),
                    TriggeredErrorTag = r.TriggeredErrorTag,
                    DurationSeconds = Math.Max(0, r.DurationSeconds),
                    AppBlurCount = Math.Max(0, r.AppBlurCount),
                    MicroCheckPassed = r.MicroCheckPassed,
                    PaceAnomalyFlag = r.PaceAnomalyFlag,
                    AttemptedAt = ToUtc(r.AttemptedAt),
                    UpdatedAt = ToUtc(r.UpdatedAt)
                });
                summary.AttemptsPulled++;
            }

            if (summary.AttemptsPulled > 0)
            {
                db.SaveChanges();
            }
        }

        private async Task SyncStudentCompetencyStatesPullWithFreezePushAsync(AppDbContext db, AtlasSyncSummary summary)
        {
            var studentLookup = BuildStudentLookup(db);
            var competencies = db.Competencies
                .Include(c => c.TopicOutpost)
                    .ThenInclude(t => t.ChapterZone)
                        .ThenInclude(cz => cz.UnitRegion)
                            .ThenInclude(ur => ur.SummaryWrittenWork)
                .ToList();

            var competencyBySyncId = competencies.ToDictionary(c => c.SyncId, c => c);

            var localStates = db.StudentCompetencyStates
                .Include(s => s.Student).ThenInclude(st => st.SchoolClass)
                .Include(s => s.Competency)
                .ToList();

            var localByKey = localStates.ToDictionary(s => (s.StudentId, s.CompetencyId));

            var remoteResponse = await _client.From<CloudAtlasStudentCompetencyState>().Get();
            var remoteStates = remoteResponse.Models ?? new List<CloudAtlasStudentCompetencyState>();
            var freezeUpdatesToPush = new List<CloudAtlasStudentCompetencyState>();
            var now = DateTime.UtcNow;

            foreach (var r in remoteStates)
            {
                if (!TryResolveStudent(studentLookup, r.ClassName, r.JournalNumber, out var student)) continue;
                if (!competencyBySyncId.TryGetValue(r.CompetencyId, out var comp)) continue;

                var region = comp.TopicOutpost.ChapterZone.UnitRegion;
                bool regionFrozen = region.IsEffectivelyFrozen;
                var key = (student.Id, comp.Id);

                if (!localByKey.TryGetValue(key, out var local))
                {
                    local = new StudentCompetencyState
                    {
                        SyncId = r.Id,
                        StudentId = student.Id,
                        CompetencyId = comp.Id,
                        Stage = (CompetencyStage)Math.Clamp(r.Stage, 0, 5),
                        HighestMedal = (MedalTier)Math.Clamp(r.HighestMedal, 0, 3),
                        IndependenceScore = Math.Clamp(r.IndependenceScore, 0.0, 1.0),
                        LastPracticedAt = ToUtc(r.LastPracticedAt),
                        NextReviewAt = ToUtc(r.NextReviewAt),
                        IsFrozen = r.IsFrozen || regionFrozen,
                        FrozenAt = (r.IsFrozen || regionFrozen) ? (ToUtc(r.FrozenAt) ?? region.FreezeAtDate ?? now) : null,
                        UpdatedAt = ToUtc(r.UpdatedAt)
                    };
                    db.StudentCompetencyStates.Add(local);
                    localByKey[key] = local;
                    summary.StatesPulled++;
                }
                else
                {
                    // Supabase/MatApp jest jedynym źródłem prawdy dla postępu (Stage/Medal/Independence/SRS)
                    local.SyncId = r.Id;
                    if (!local.IsFrozen)
                    {
                        local.Stage = (CompetencyStage)Math.Clamp(r.Stage, 0, 5);
                        local.HighestMedal = (MedalTier)Math.Clamp(r.HighestMedal, 0, 3);
                        local.IndependenceScore = Math.Clamp(r.IndependenceScore, 0.0, 1.0);
                        local.LastPracticedAt = ToUtc(r.LastPracticedAt);
                        local.NextReviewAt = ToUtc(r.NextReviewAt);
                    }

                    if (regionFrozen && !local.IsFrozen)
                    {
                        local.IsFrozen = true;
                        local.FrozenAt ??= region.FreezeAtDate ?? now;
                    }
                    local.UpdatedAt = ToUtc(r.UpdatedAt);
                    summary.StatesPulled++;
                }

                // Jeśli nauczyciel zamroził dział w GradebookApp, a w chmurze rekord ucznia nie jest jeszcze zamrożony -> wypychamy wyłącznie zamrożenie
                if ((local.IsFrozen || regionFrozen) && !r.IsFrozen)
                {
                    r.IsFrozen = true;
                    r.FrozenAt = local.FrozenAt ?? region.FreezeAtDate ?? now;
                    r.UpdatedAt = now;
                    freezeUpdatesToPush.Add(r);
                }
            }

            if (summary.StatesPulled > 0)
            {
                db.SaveChanges();
            }

            if (freezeUpdatesToPush.Any())
            {
                await _client.From<CloudAtlasStudentCompetencyState>().Upsert(freezeUpdatesToPush);
                summary.FrozenStatesPushed += freezeUpdatesToPush.Count;
            }
        }

        private async Task PullStudentRankingSettingsAsync(AppDbContext db, AtlasSyncSummary summary)
        {
            var studentLookup = BuildStudentLookup(db);
            var localSettings = db.StudentRankingSettings.ToDictionary(s => s.StudentId);

            var remoteResponse = await _client.From<CloudAtlasStudentRankingSettings>().Get();
            var remoteSettings = remoteResponse.Models ?? new List<CloudAtlasStudentRankingSettings>();

            int changed = 0;
            foreach (var r in remoteSettings)
            {
                if (!TryResolveStudent(studentLookup, r.ClassName, r.JournalNumber, out var student))
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[CloudAtlasSync] Pominięto StudentRankingSettings (brak lokalnego ucznia): {r.ClassName} #{r.JournalNumber}");
                    continue;
                }

                var remoteMode = (RankingPrivacyMode)Math.Clamp(r.PrivacyMode, 0, 2);
                var remoteConsent = ToUtc(r.OptInConsentAt);
                var remoteUpdated = ToUtc(r.UpdatedAt);

                if (!localSettings.TryGetValue(student.Id, out var local))
                {
                    local = new StudentRankingSettings
                    {
                        SyncId = r.Id,
                        StudentId = student.Id,
                        PrivacyMode = remoteMode,
                        DisplayAlias = r.DisplayAlias,
                        OptInConsentAt = remoteConsent,
                        UpdatedAt = remoteUpdated
                    };
                    db.StudentRankingSettings.Add(local);
                    localSettings[student.Id] = local;
                    changed++;
                }
                else
                {
                    bool hasDiff =
                        local.SyncId != r.Id ||
                        local.PrivacyMode != remoteMode ||
                        !string.Equals(local.DisplayAlias, r.DisplayAlias, StringComparison.Ordinal) ||
                        local.OptInConsentAt != remoteConsent ||
                        local.UpdatedAt != remoteUpdated;

                    if (hasDiff)
                    {
                        local.SyncId = r.Id;
                        local.PrivacyMode = remoteMode;
                        local.DisplayAlias = r.DisplayAlias;
                        local.OptInConsentAt = remoteConsent;
                        local.UpdatedAt = remoteUpdated;
                        db.Entry(local).State = EntityState.Modified;
                        changed++;
                    }
                }
            }

            if (changed > 0)
            {
                db.SaveChanges();
                summary.RankingSettingsSynced += changed;
            }
        }

        private async Task PullWeeklyProgressSnapshotsAsync(AppDbContext db, AtlasSyncSummary summary)
        {
            var studentLookup = BuildStudentLookup(db);
            var localByKey = db.WeeklyProgressSnapshots
                .ToDictionary(s => (s.StudentId, s.WeekStartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

            var remoteResponse = await _client.From<CloudAtlasWeeklyProgressSnapshot>().Get();
            var remoteSnapshots = remoteResponse.Models ?? new List<CloudAtlasWeeklyProgressSnapshot>();

            foreach (var r in remoteSnapshots)
            {
                if (!TryResolveStudent(studentLookup, r.ClassName, r.JournalNumber, out var student)) continue;
                if (!DateTime.TryParseExact(r.WeekStartDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var weekDate))
                {
                    continue;
                }

                var key = (student.Id, r.WeekStartDate);
                if (!localByKey.TryGetValue(key, out var local))
                {
                    local = new WeeklyProgressSnapshot
                    {
                        SyncId = r.Id,
                        StudentId = student.Id,
                        SchoolClassId = student.SchoolClassId,
                        WeekStartDate = weekDate,
                        CreatedAt = ToUtc(r.CreatedAt)
                    };
                    db.WeeklyProgressSnapshots.Add(local);
                    localByKey[key] = local;
                }

                local.SyncId = r.Id;
                local.SchoolClassId = student.SchoolClassId;
                local.MissionsCompletedCount = r.MissionsCompletedCount;
                local.TasksSolvedCount = r.TasksSolvedCount;
                local.CompetenciesMasteredCount = r.CompetenciesMasteredCount;
                local.AverageIndependenceScore = r.AverageIndependenceScore;
                local.TotalPracticeSeconds = r.TotalPracticeSeconds;
                local.WeeklyPoints = r.WeeklyPoints;
                local.BronzeMedalsCount = r.BronzeMedalsCount;
                local.SilverMedalsCount = r.SilverMedalsCount;
                local.GoldMedalsCount = r.GoldMedalsCount;
                local.UpdatedAt = ToUtc(r.UpdatedAt);
                summary.WeeklySnapshotsPulled++;
            }

            if (summary.WeeklySnapshotsPulled > 0)
            {
                db.SaveChanges();
            }
        }

        // =====================================================================
        // 3. ETAP 2: WYJĄTKI ŚCIEŻKI, ŻAR, BESTIARIUSZ, MARGINES, REKONESANS, TELEMETRIA
        // =====================================================================

        private async Task SyncStage2DataAsync(AppDbContext db, AtlasSyncSummary summary)
        {
            var studentLookup = BuildStudentLookup(db);
            var classLookup = db.Classes.ToDictionary(c => c.Name.Trim().ToLowerInvariant(), c => c.Id);
            var competencyBySyncId = db.Competencies.ToDictionary(c => c.SyncId, c => c.Id);
            var missionBySyncId = db.Missions.ToDictionary(m => m.SyncId, m => m.Id);
            var pdfBySyncId = db.PdfMaterials.ToDictionary(p => p.SyncId, p => p.Id);

            // 3.1. PUSH: StudentPathOverrides (decyzje nauczyciela)
            try
            {
                var localOverrides = db.StudentPathOverrides
                    .Include(x => x.Student).ThenInclude(s => s.SchoolClass)
                    .Include(x => x.UnitRegion)
                    .Include(x => x.ChapterZone)
                    .Where(x => x.Student != null && x.Student.SchoolClass != null)
                    .ToList();

                var cloudOverrides = localOverrides.Select(x => new CloudAtlasStudentPathOverride
                {
                    Id = x.SyncId,
                    LocalId = x.Id,
                    ClassName = x.Student.SchoolClass.Name,
                    JournalNumber = x.Student.JournalNumber,
                    UnitRegionId = x.UnitRegion?.SyncId,
                    ChapterZoneId = x.ChapterZone?.SyncId,
                    BypassLinearOrder = x.BypassLinearOrder,
                    Reason = x.Reason,
                    UpdatedAt = ToUtc(x.UpdatedAt)
                }).ToList();

                if (cloudOverrides.Any())
                {
                    await _client.From<CloudAtlasStudentPathOverride>().Upsert(cloudOverrides);
                    summary.Stage2RecordsSynced += cloudOverrides.Count;
                }
                await DeleteOrphansAsync<CloudAtlasStudentPathOverride>(localOverrides.Select(x => x.SyncId).ToHashSet());
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie StudentPathOverrides: {ex.Message}");
            }

            // 3.2. PULL: StudentEmber (Żar 2.0 / Palenisko — Single Source of Truth: Supabase)
            try
            {
                var localEmbers = db.StudentEmbers.ToDictionary(e => e.StudentId);
                var remoteRes = await _client.From<CloudAtlasStudentEmber>().Get();
                int changed = 0;
                foreach (var r in remoteRes.Models ?? new List<CloudAtlasStudentEmber>())
                {
                    if (!TryResolveStudent(studentLookup, r.ClassName, r.JournalNumber, out var student)) continue;
                    if (!localEmbers.TryGetValue(student.Id, out var local))
                    {
                        local = new StudentEmber { SyncId = r.Id, StudentId = student.Id };
                        db.StudentEmbers.Add(local);
                        localEmbers[student.Id] = local;
                    }
                    local.SyncId = r.Id;
                    local.EmberLevel = Math.Max(0.0, r.EmberLevel);
                    local.LastHonestSessionAt = ToUtc(r.LastHonestSessionAt);
                    local.ActiveDaysCount = Math.Max(0, r.ActiveDaysCount);
                    local.LastFuelAt = ToUtc(r.LastFuelAt ?? r.LastHonestSessionAt);
                    local.LastEvaluatedAt = ToUtc(r.LastEvaluatedAt ?? r.UpdatedAt);
                    local.ReachedOptimalSinceZero = r.ReachedOptimalSinceZero || local.EmberLevel >= 70.0;
                    local.WeeklyHearthPoints = Math.Max(0.0, r.WeeklyHearthPoints);
                    local.WeeklyHearthWeekStart =
                        !string.IsNullOrWhiteSpace(r.WeeklyHearthWeekStart) &&
                        DateTime.TryParseExact(
                            r.WeeklyHearthWeekStart.Trim().Substring(0, Math.Min(10, r.WeeklyHearthWeekStart.Trim().Length)),
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                            out var hWeekStart)
                            ? hWeekStart
                            : null;
                    local.TotalHearthPoints = Math.Max(0.0, r.TotalHearthPoints);
                    local.OptimalHoursTotal = Math.Max(0.0, r.OptimalHoursTotal);
                    local.UpdatedAt = ToUtc(r.UpdatedAt);
                    changed++;
                }
                if (changed > 0) { db.SaveChanges(); summary.Stage2RecordsSynced += changed; }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie StudentEmber: {ex.Message}");
            }

            // 3.3. PULL: StudentErrorTraps (Bestiariusz 2.0 — Single Source of Truth: Supabase)
            try
            {
                var localTraps = db.StudentErrorTraps.ToDictionary(t => (t.StudentId, t.ErrorTag));
                var remoteRes = await _client.From<CloudAtlasStudentErrorTrap>().Get();
                int changed = 0;
                foreach (var r in remoteRes.Models ?? new List<CloudAtlasStudentErrorTrap>())
                {
                    if (!TryResolveStudent(studentLookup, r.ClassName, r.JournalNumber, out var student)) continue;
                    int? localCompId = r.CompetencyId.HasValue && competencyBySyncId.TryGetValue(r.CompetencyId.Value, out var cid) ? cid : null;
                    var key = (student.Id, r.ErrorTag);
                    if (!localTraps.TryGetValue(key, out var local))
                    {
                        local = new StudentErrorTrap { SyncId = r.Id, StudentId = student.Id, ErrorTag = r.ErrorTag };
                        db.StudentErrorTraps.Add(local);
                        localTraps[key] = local;
                    }
                    local.SyncId = r.Id;
                    local.DisplayLabel = r.DisplayLabel;
                    local.CompetencyId = localCompId;
                    local.OccurrencesCount = Math.Max(0, r.OccurrencesCount);
                    local.TamingStreak = Math.Max(0, r.TamingStreak);
                    local.IsTamed = r.IsTamed;
                    local.LastTriggeredAt = ToUtc(r.LastTriggeredAt);
                    local.LastTamedAttemptAt = ToUtc(r.LastTamedAttemptAt);
                    local.ThreatScore = Math.Clamp(r.ThreatScore, 0.0, 100.0);
                    local.LifetimeErrors = Math.Max(Math.Max(0, r.LifetimeErrors), local.OccurrencesCount);
                    local.RelapseCount = Math.Max(0, r.RelapseCount);
                    local.ConsecutiveCleanPasses = Math.Max(0, r.ConsecutiveCleanPasses);
                    local.WasEverActive = r.WasEverActive || local.ThreatScore >= 35.0 || local.IsTamed;
                    local.UpdatedAt = ToUtc(r.UpdatedAt);
                    changed++;
                }
                if (changed > 0) { db.SaveChanges(); summary.Stage2RecordsSynced += changed; }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie StudentErrorTraps: {ex.Message}");
            }

            // 3.4. PULL: Zagregowana Heatmapa Marginesu (100% anonimowy widok atlas_margin_heatmap_view)
            try
            {
                var heatmapRows = await PullMarginHeatmapViewAsync();
                summary.MarginHeatmapRowsPulled = heatmapRows.Count;
                summary.Stage2RecordsSynced += heatmapRows.Count;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie atlas_margin_heatmap_view: {ex.Message}");
            }

            // 3.4b. PULL: PdfMarginPins (opcjonalny backup lokalny do pracy offline)
            try
            {
                var localPinIds = db.PdfMarginPins.Select(p => p.SyncId).ToHashSet();
                var remoteRes = await _client.From<CloudAtlasPdfMarginPin>().Get();
                int added = 0;
                foreach (var r in remoteRes.Models ?? new List<CloudAtlasPdfMarginPin>())
                {
                    if (localPinIds.Contains(r.Id)) continue;
                    if (!pdfBySyncId.TryGetValue(r.PdfMaterialId, out int localPdfId)) continue;
                    int? classId = !string.IsNullOrWhiteSpace(r.ClassName) && classLookup.TryGetValue(r.ClassName.Trim().ToLowerInvariant(), out var scId) ? scId : null;

                    db.PdfMarginPins.Add(new PdfMarginPin
                    {
                        SyncId = r.Id,
                        PdfMaterialId = localPdfId,
                        SchoolClassId = classId,
                        StudentAnonHash = r.StudentAnonHash,
                        PageNumber = Math.Max(1, r.PageNumber),
                        XPercent = Math.Clamp(r.XPercent, 0, 100),
                        YPercent = Math.Clamp(r.YPercent, 0, 100),
                        ParagraphAnchor = r.ParagraphAnchor,
                        NoteCategory = (MarginPinCategory)Math.Clamp(r.NoteCategory, 0, 3),
                        CreatedAt = ToUtc(r.CreatedAt),
                        UpdatedAt = ToUtc(r.UpdatedAt)
                    });
                    added++;
                }
                if (added > 0) { db.SaveChanges(); summary.Stage2RecordsSynced += added; }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie PdfMarginPins: {ex.Message}");
            }

            // 3.5. PUSH/MERGE: RetakeRecons (nauczyciel generuje z prac pisemnych, MatApp aktualizuje postęp i status ReadyForRetake)
            try
            {
                var localRecons = db.RetakeRecons
                    .Include(x => x.Student).ThenInclude(s => s.SchoolClass)
                    .Include(x => x.WrittenWork)
                    .Where(x => x.Student != null && x.Student.SchoolClass != null && x.WrittenWork != null)
                    .ToList();

                var remoteRes = await _client.From<CloudAtlasRetakeRecon>().Get();
                var remoteByKey = (remoteRes.Models ?? new List<CloudAtlasRetakeRecon>())
                    .ToDictionary(r => ($"{r.ClassName.Trim().ToLowerInvariant()}|{r.JournalNumber}|{r.CloudWorkId}"));

                var toPush = new List<CloudAtlasRetakeRecon>();
                int pulled = 0;

                foreach (var local in localRecons)
                {
                    string key = $"{local.Student.SchoolClass.Name.Trim().ToLowerInvariant()}|{local.Student.JournalNumber}|{local.WrittenWorkId}";
                    bool remoteExists = remoteByKey.TryGetValue(key, out var remote);

                    if (remoteExists && remote != null)
                    {
                        // Zawsze przejmujemy z MatApp postęp ukończonych misji oraz status ReadyForRetake (Single Source of Truth postępu)
                        bool remoteProgressed =
                            remote.CompletedMissionsCount > local.CompletedMissionsCount ||
                            (remote.Status == (int)RetakeReconStatus.ReadyForRetake && local.Status == RetakeReconStatus.Active) ||
                            ToUtc(remote.UpdatedAt) > ToUtc(local.UpdatedAt).AddSeconds(1);

                        if (remoteProgressed)
                        {
                            local.SyncId = remote.Id;
                            local.CompletedMissionsCount = Math.Max(local.CompletedMissionsCount, Math.Max(0, remote.CompletedMissionsCount));
                            if (local.Status != RetakeReconStatus.Archived)
                            {
                                local.Status = (RetakeReconStatus)Math.Clamp(remote.Status, 0, 2);
                            }
                            if (ToUtc(remote.UpdatedAt) > ToUtc(local.UpdatedAt))
                            {
                                local.UpdatedAt = ToUtc(remote.UpdatedAt);
                            }
                            pulled++;
                        }

                        // Jeśli lokalne dane nie są nowsze i remote już istnieje z tym samym zakresem, nie musimy wypychać ponownie
                        if (remoteProgressed && ToUtc(remote.UpdatedAt) >= ToUtc(local.UpdatedAt))
                        {
                            continue;
                        }
                    }

                    toPush.Add(new CloudAtlasRetakeRecon
                    {
                        Id = remote?.Id ?? local.SyncId,
                        LocalId = local.Id,
                        ClassName = local.Student.SchoolClass.Name,
                        JournalNumber = local.Student.JournalNumber,
                        CloudWorkId = local.WrittenWorkId,
                        WorkTitle = local.WrittenWork.Title,
                        WeakCompetenciesJson = ToPostgrestJsonObject(local.WeakCompetenciesJson),
                        Status = (int)local.Status,
                        CompletedMissionsCount = local.CompletedMissionsCount,
                        RequiredMissionsCount = local.RequiredMissionsCount,
                        CreatedAt = ToUtc(local.CreatedAt),
                        UpdatedAt = ToUtc(local.UpdatedAt)
                    });
                }

                if (pulled > 0)
                {
                    db.SaveChanges();
                    summary.RetakeReconsSynced += pulled;
                    summary.Stage2RecordsSynced += pulled;
                }
                if (toPush.Any())
                {
                    await _client.From<CloudAtlasRetakeRecon>().Upsert(toPush);
                    summary.RetakeReconsSynced += toPush.Count;
                    summary.Stage2RecordsSynced += toPush.Count;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie RetakeRecons: {ex.Message}");
            }

            // 3.6. PULL: StudentTelemetryFlags (wyłącznie dla nauczyciela)
            try
            {
                var localFlags = db.StudentTelemetryFlags.ToDictionary(f => f.SyncId);
                var remoteRes = await _client.From<CloudAtlasStudentTelemetryFlag>().Get();
                int changed = 0;
                foreach (var r in remoteRes.Models ?? new List<CloudAtlasStudentTelemetryFlag>())
                {
                    if (!TryResolveStudent(studentLookup, r.ClassName, r.JournalNumber, out var student)) continue;
                    int? localMissionId = r.MissionId.HasValue && missionBySyncId.TryGetValue(r.MissionId.Value, out var mid) ? mid : null;
                    int? localWorkId = r.CloudWorkId.HasValue ? (int)r.CloudWorkId.Value : null;

                    if (!localFlags.TryGetValue(r.Id, out var local))
                    {
                        local = new StudentTelemetryFlag
                        {
                            SyncId = r.Id,
                            StudentId = student.Id,
                            MissionId = localMissionId,
                            WrittenWorkId = localWorkId,
                            FlagType = (TelemetryFlagType)Math.Clamp(r.FlagType, 1, 4),
                            Severity = (TelemetryFlagSeverity)Math.Clamp(r.Severity, 1, 3),
                            DetailsJson = FromPostgrestJsonObject(r.DetailsJson),
                            IsReviewedByTeacher = r.IsReviewedByTeacher,
                            DetectedAt = ToUtc(r.DetectedAt),
                            UpdatedAt = ToUtc(r.UpdatedAt)
                        };
                        db.StudentTelemetryFlags.Add(local);
                        localFlags[r.Id] = local;
                        changed++;
                    }
                    else if (ToUtc(r.UpdatedAt) > ToUtc(local.UpdatedAt))
                    {
                        local.Severity = (TelemetryFlagSeverity)Math.Clamp(r.Severity, 1, 3);
                        local.DetailsJson = FromPostgrestJsonObject(r.DetailsJson);
                        local.UpdatedAt = ToUtc(r.UpdatedAt);
                        changed++;
                    }
                }
                if (changed > 0)
                {
                    db.SaveChanges();
                    summary.TelemetryFlagsPulled += changed;
                    summary.Stage2RecordsSynced += changed;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie StudentTelemetryFlags: {ex.Message}");
            }
        }

        /// <summary>
        /// Pobiera 100% anonimowy widok zagregowanej Heatmapy Marginesu (atlas_margin_heatmap_view)
        /// z Supabase i zapisuje go w lokalnym cache dla panelu nauczyciela.
        /// </summary>
        public async Task<List<AtlasDataService.MarginHeatmapClusterDto>> PullMarginHeatmapViewAsync()
        {
            var remoteRes = await _client.From<CloudAtlasMarginHeatmapRow>().Get();
            var rows = (remoteRes.Models ?? new List<CloudAtlasMarginHeatmapRow>())
                .Select(r => new AtlasDataService.MarginHeatmapClusterDto
                {
                    PdfMaterialSyncId = r.PdfMaterialId,
                    ClassName = r.ClassName,
                    PageNumber = Math.Max(1, r.PageNumber),
                    ClusterX = r.ClusterX,
                    ClusterY = r.ClusterY,
                    ParagraphAnchor = r.ParagraphAnchor,
                    PinCount = Math.Max(0, r.PinCount),
                    CenterXPercent = r.CenterXPercent,
                    CenterYPercent = r.CenterYPercent,
                    FormulaCount = Math.Max(0, r.FormulaCount),
                    TransitionCount = Math.Max(0, r.TransitionCount),
                    DefinitionCount = Math.Max(0, r.DefinitionCount),
                    LastPinnedAt = ToUtc(r.LastPinnedAt)
                })
                .ToList();

            AtlasDataService.SaveMarginHeatmapCache(rows);
            return rows;
        }

        // =====================================================================
        // 4. ETAP 3: EKSPEDYCJA KLASOWA CO-OP (PUSH + PROGRESS PULL) I ARENA BOSSA (PULL)
        // =====================================================================

        private async Task SyncStage3DataAsync(AppDbContext db, AtlasSyncSummary summary)
        {
            var studentLookup = BuildStudentLookup(db);
            var regionBySyncId = db.UnitRegions.ToDictionary(r => r.SyncId, r => r.Id);
            var chapterBySyncId = db.ChapterZones.ToDictionary(c => c.SyncId, c => c.Id);

            // 4.1. PUSH: ClassExpeditions (konfiguracja Wspólnej Mgły i Ekspedycji Klasowej Co-op)
            try
            {
                var localExpeditions = db.ClassExpeditions
                    .Include(e => e.SchoolClass)
                    .Include(e => e.UnitRegion)
                        .ThenInclude(u => u.SummaryWrittenWork)
                    .Where(e => e.SchoolClass != null && e.UnitRegion != null)
                    .ToList();

                // Uzgadniamy SyncId po kluczu naturalnym (class_name, unit_region_id), aby stara baza nie powodowała 23505
                var remoteExpRes = await _client.From<CloudAtlasClassExpedition>().Get();
                var remoteExpByKey = (remoteExpRes.Models ?? new List<CloudAtlasClassExpedition>())
                    .Where(r => !string.IsNullOrWhiteSpace(r.ClassName))
                    .GroupBy(r => (r.ClassName.Trim().ToLowerInvariant(), r.UnitRegionId))
                    .ToDictionary(g => g.Key, g => g.First());

                bool expReconciled = false;
                var usedExpSyncIds = localExpeditions.Select(e => e.SyncId).ToHashSet();
                foreach (var exp in localExpeditions)
                {
                    var key = (exp.SchoolClass.Name.Trim().ToLowerInvariant(), exp.UnitRegion.SyncId);
                    if (remoteExpByKey.TryGetValue(key, out var remoteExp) && remoteExp.Id != exp.SyncId)
                    {
                        if (!usedExpSyncIds.Contains(remoteExp.Id))
                        {
                            usedExpSyncIds.Remove(exp.SyncId);
                            exp.SyncId = remoteExp.Id;
                            usedExpSyncIds.Add(exp.SyncId);
                            expReconciled = true;
                        }
                        else
                        {
                            await _client.From<CloudAtlasClassExpedition>().Where(x => x.Id == remoteExp.Id).Delete();
                        }
                    }
                }
                if (expReconciled)
                {
                    db.SaveChanges();
                }

                var cloudExpeditions = localExpeditions
                    .GroupBy(e => (e.SchoolClass.Name.Trim().ToLowerInvariant(), e.UnitRegion.SyncId))
                    .Select(g => g.OrderByDescending(i => i.UpdatedAt).First())
                    .Select(e => new CloudAtlasClassExpedition
                    {
                        Id = e.SyncId,
                        LocalId = e.Id,
                        ClassName = e.SchoolClass.Name.Trim(),
                        UnitRegionId = e.UnitRegion.SyncId,
                        Title = e.Title,
                        TargetPercent = Math.Clamp(e.TargetPercent, 1, 100),
                        DeadlineAt = ToUtc(e.DeadlineAt ?? e.UnitRegion.SummaryWrittenWork?.DateWritten),
                        IsEnabled = e.IsEnabled,
                        RewardBadgeLabel = e.RewardBadgeLabel,
                        UpdatedAt = ToUtc(e.UpdatedAt)
                    }).ToList();

                if (cloudExpeditions.Any())
                {
                    await _client.From<CloudAtlasClassExpedition>().Upsert(cloudExpeditions);
                    summary.ExpeditionsSynced += cloudExpeditions.Count;
                }

                await DeleteOrphansAsync<CloudAtlasClassExpedition>(
                    localExpeditions.Select(e => e.SyncId).ToHashSet());
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie ClassExpeditions: {ex.Message}");
            }

            // 4.2. PULL: Zbiorczy podgląd postępu Ekspedycji (100% anonimowy widok atlas_class_expedition_progress_view)
            try
            {
                var remoteProgressRes = await _client.From<CloudAtlasClassExpeditionProgressRow>().Get();
                var progressRows = (remoteProgressRes.Models ?? new List<CloudAtlasClassExpeditionProgressRow>())
                    .Select(r => new AtlasDataService.ClassExpeditionProgressPreviewDto
                    {
                        ExpeditionId = r.ExpeditionId,
                        ClassName = r.ClassName,
                        UnitRegionSyncId = r.UnitRegionId,
                        TargetPercent = Math.Clamp(r.TargetPercent, 1, 100),
                        CurrentPercent = Math.Clamp(r.CurrentPercent, 0.0, 100.0),
                        RemainingFogPercent = Math.Clamp(r.RemainingFogPercent, 0.0, 100.0),
                        CompletedExpedition = r.CompletedExpedition,
                        ActiveParticipantsCount = Math.Max(0, r.ActiveParticipantsCount),
                        FromCloudCache = true,
                        UpdatedAt = ToUtc(r.UpdatedAt)
                    })
                    .ToList();

                AtlasDataService.SaveClassExpeditionProgressCache(progressRows);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie atlas_class_expedition_progress_view: {ex.Message}");
            }

            // 4.3. PULL: ArenaSessions (Single Source of Truth: Supabase / MatApp API -> SQLite)
            try
            {
                var localArenasBySyncId = db.ArenaSessions.ToDictionary(a => a.SyncId);
                var remoteRes = await _client.From<CloudAtlasArenaSession>().Get();
                int changed = 0;

                foreach (var r in remoteRes.Models ?? new List<CloudAtlasArenaSession>())
                {
                    if (r.TotalTasks <= 0) continue;
                    string breakdownStr = FromPostgrestJsonObject(r.BreakdownJson) ?? "{}";
                    // Pomijamy nieukończone sesje (w trakcie rozwiązywania)
                    if (breakdownStr.Contains("\"in_progress\"", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!TryResolveStudent(studentLookup, r.ClassName, r.JournalNumber, out var student)) continue;
                    if (!regionBySyncId.TryGetValue(r.UnitRegionId, out int localRegionId)) continue;
                    int? localChapterId = r.ChapterZoneId.HasValue && chapterBySyncId.TryGetValue(r.ChapterZoneId.Value, out int chId)
                        ? chId
                        : null;

                    if (!localArenasBySyncId.TryGetValue(r.Id, out var local))
                    {
                        local = new ArenaSession
                        {
                            SyncId = r.Id,
                            StudentId = student.Id,
                            UnitRegionId = localRegionId,
                            ChapterZoneId = localChapterId,
                            Mode = (ArenaMode)Math.Clamp(r.Mode, 1, 3),
                            TimerEnabled = r.TimerEnabled,
                            TimeLimitSeconds = r.TimeLimitSeconds,
                            DurationSeconds = Math.Max(0, r.DurationSeconds),
                            TotalTasks = Math.Max(0, r.TotalTasks),
                            CorrectTasks = Math.Max(0, r.CorrectTasks),
                            ScorePercent = Math.Clamp(r.ScorePercent, 0.0, 100.0),
                            IndependenceScore = Math.Clamp(r.IndependenceScore, 0.0, 1.0),
                            BreakdownJson = breakdownStr,
                            IsFrozenPractice = r.IsFrozenPractice,
                            CompletedAt = ToUtc(r.CompletedAt),
                            UpdatedAt = ToUtc(r.UpdatedAt)
                        };
                        db.ArenaSessions.Add(local);
                        localArenasBySyncId[r.Id] = local;
                        changed++;
                    }
                    else if (ToUtc(r.UpdatedAt) > ToUtc(local.UpdatedAt))
                    {
                        local.UnitRegionId = localRegionId;
                        local.ChapterZoneId = localChapterId;
                        local.Mode = (ArenaMode)Math.Clamp(r.Mode, 1, 3);
                        local.TimerEnabled = r.TimerEnabled;
                        local.TimeLimitSeconds = r.TimeLimitSeconds;
                        local.DurationSeconds = Math.Max(0, r.DurationSeconds);
                        local.TotalTasks = Math.Max(0, r.TotalTasks);
                        local.CorrectTasks = Math.Max(0, r.CorrectTasks);
                        local.ScorePercent = Math.Clamp(r.ScorePercent, 0.0, 100.0);
                        local.IndependenceScore = Math.Clamp(r.IndependenceScore, 0.0, 1.0);
                        local.BreakdownJson = breakdownStr;
                        local.IsFrozenPractice = r.IsFrozenPractice;
                        local.CompletedAt = ToUtc(r.CompletedAt);
                        local.UpdatedAt = ToUtc(r.UpdatedAt);
                        changed++;
                    }
                }

                if (changed > 0)
                {
                    db.SaveChanges();
                    summary.ArenaSessionsPulled += changed;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CloudAtlasSync] Ostrzeżenie ArenaSessions: {ex.Message}");
            }
        }

        // =====================================================================
        // POMOCNICZE
        // =====================================================================

        private static Dictionary<(string classKey, int journalNumber), Student> BuildStudentLookup(AppDbContext db)
        {
            var dict = new Dictionary<(string, int), Student>();
            foreach (var s in db.Students.Include(x => x.SchoolClass).ToList())
            {
                if (s.SchoolClass == null) continue;
                var key = (s.SchoolClass.Name.Trim().ToLowerInvariant(), s.JournalNumber);
                dict.TryAdd(key, s);
            }
            return dict;
        }

        private static bool TryResolveStudent(
            Dictionary<(string classKey, int journalNumber), Student> lookup,
            string? className,
            int journalNumber,
            out Student student)
        {
            if (string.IsNullOrWhiteSpace(className))
            {
                student = null!;
                return false;
            }
            return lookup.TryGetValue((className.Trim().ToLowerInvariant(), journalNumber), out student!);
        }

        /// <summary>
        /// Konwertuje łańcuch JSON na czyste typy CLR (Dictionary/List/prymitywy),
        /// dzięki czemu serializer Newtonsoft.Json wewnątrz Supabase.Postgrest wysyła natywny obiekt JSONB.
        /// </summary>
        private static object? ToPostgrestJsonObject(string? rawJson)
        {
            if (string.IsNullOrWhiteSpace(rawJson)) return null;
            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                return ConvertJsonElement(doc.RootElement);
            }
            catch
            {
                return rawJson;
            }
        }

        private static object? ConvertJsonElement(JsonElement el) => el.ValueKind switch
        {
            JsonValueKind.Object => el.EnumerateObject().ToDictionary(p => p.Name, p => ConvertJsonElement(p.Value)),
            JsonValueKind.Array => el.EnumerateArray().Select(ConvertJsonElement).ToList(),
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.TryGetInt64(out long l) ? l : el.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };

        /// <summary>
        /// Konwertuje obiekt zdeserializowany z kolumny JSONB (np. JObject/JArray z Supabase.Postgrest)
        /// z powrotem na czysty tekst JSON do zapisu w SQLite.
        /// </summary>
        private static string? FromPostgrestJsonObject(object? value)
        {
            if (value == null) return null;
            string text = value.ToString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text)) return null;

            try
            {
                using var doc = JsonDocument.Parse(text);
                return JsonSerializer.Serialize(doc.RootElement);
            }
            catch
            {
                return JsonSerializer.Serialize(value);
            }
        }

        private static DateTime ToUtc(DateTime dt) =>
            dt.Kind == DateTimeKind.Utc ? dt : DateTime.SpecifyKind(dt, DateTimeKind.Utc);

        private static DateTime? ToUtc(DateTime? dt) =>
            dt.HasValue ? ToUtc(dt.Value) : null;
    }
}
