using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace GradebookApp.Services
{
    public sealed record TaskCompetencyTagInput(
        int CompetencyId,
        DifficultyLevel? DifficultyLevel = null,
        bool IsPrimary = false
    );

    /// <summary>
    /// Serwis domenowy i dostępu do danych dla modułu "Kartografia Wiedzy / Atlas" w GradebookApp.
    /// Obsługuje hierarchię Dział -> Rozdział -> Temat -> Kompetencje, relacje M:N ze sprawdzianami,
    /// materiały PDF, misje A/B/C, zamrażanie działów, przeliczanie stanów (0-5) + medali + SRS oraz RODO/snapshoty.
    /// </summary>
    public class AtlasDataService : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly bool _ownsContext;

        private static readonly JsonSerializerOptions PayloadJsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        public AtlasDataService()
        {
            _db = new AppDbContext();
            _ownsContext = true;
        }

        public AtlasDataService(AppDbContext dbContext, bool ownsContext = false)
        {
            _db = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
            _ownsContext = ownsContext;
        }

        public void Dispose()
        {
            if (_ownsContext)
            {
                _db.Dispose();
            }
        }

        // =====================================================================
        // 1. HIERARCHIA ATLASU: UnitRegion -> ChapterZone -> TopicOutpost -> Competency
        // =====================================================================

        public List<UnitRegion> GetAtlasTree(int? schoolClassId = null)
        {
            _db.ChangeTracker.Clear();

            IQueryable<UnitRegion> query = _db.UnitRegions
                .Include(u => u.SchoolClass)
                .Include(u => u.SummaryWrittenWork)
                .Include(u => u.PdfMaterials)
                .Include(u => u.ChapterZones)
                    .ThenInclude(c => c.TopicOutposts)
                        .ThenInclude(t => t.Competencies)
                .Include(u => u.ChapterZones)
                    .ThenInclude(c => c.TopicOutposts)
                        .ThenInclude(t => t.Missions)
                            .ThenInclude(m => m.Tasks);

            if (schoolClassId.HasValue)
            {
                query = query.Where(u => u.SchoolClassId == null || u.SchoolClassId == schoolClassId.Value);
            }

            var regions = query
                .OrderBy(u => u.OrderIndex)
                .ThenBy(u => u.Id)
                .ToList();

            foreach (var region in regions)
            {
                region.ChapterZones = region.ChapterZones.OrderBy(c => c.OrderIndex).ThenBy(c => c.Id).ToList();
                foreach (var chapter in region.ChapterZones)
                {
                    chapter.TopicOutposts = chapter.TopicOutposts.OrderBy(t => t.OrderIndex).ThenBy(t => t.Id).ToList();
                    foreach (var topic in chapter.TopicOutposts)
                    {
                        topic.Competencies = topic.Competencies.OrderBy(x => x.DifficultyLevel).ThenBy(x => x.Code).ToList();
                        topic.Missions = topic.Missions.OrderBy(m => m.OrderIndex).ThenBy(m => m.Id).ToList();
                        foreach (var mission in topic.Missions)
                        {
                            mission.Tasks = mission.Tasks.OrderBy(mt => mt.OrderIndex).ThenBy(mt => mt.Id).ToList();
                        }
                    }
                }
            }

            return regions;
        }

        public UnitRegion SaveUnitRegion(UnitRegion region)
        {
            var now = DateTime.UtcNow;
            if (region.Id == 0)
            {
                if (region.SyncId == Guid.Empty) region.SyncId = Guid.NewGuid();
                region.CreatedAt = now;
                region.UpdatedAt = now;
                _db.UnitRegions.Add(region);
            }
            else
            {
                var tracked = _db.UnitRegions.Find(region.Id)
                    ?? throw new InvalidOperationException($"Nie znaleziono działu (UnitRegion) o Id={region.Id}.");

                tracked.Name = region.Name.Trim();
                tracked.Description = region.Description;
                tracked.OrderIndex = region.OrderIndex;
                tracked.IconKey = region.IconKey;
                tracked.ColorHex = region.ColorHex;
                tracked.SchoolClassId = region.SchoolClassId;
                tracked.CurriculumNodeId = region.CurriculumNodeId;
                tracked.SummaryWrittenWorkId = region.SummaryWrittenWorkId;
                tracked.FreezeAtDate = region.FreezeAtDate;
                tracked.IsFrozen = region.IsFrozen;
                tracked.EnforceLinearOrder = region.EnforceLinearOrder;
                tracked.UpdatedAt = now;
                region = tracked;
            }

            _db.SaveChanges();
            return region;
        }

        public void DeleteUnitRegion(int unitRegionId)
        {
            var tracked = _db.UnitRegions.Find(unitRegionId);
            if (tracked != null)
            {
                _db.UnitRegions.Remove(tracked);
                _db.SaveChanges();
            }
        }

        public ChapterZone SaveChapterZone(ChapterZone chapter)
        {
            var now = DateTime.UtcNow;
            if (chapter.Id == 0)
            {
                if (chapter.SyncId == Guid.Empty) chapter.SyncId = Guid.NewGuid();
                chapter.CreatedAt = now;
                chapter.UpdatedAt = now;
                _db.ChapterZones.Add(chapter);
            }
            else
            {
                var tracked = _db.ChapterZones.Find(chapter.Id)
                    ?? throw new InvalidOperationException($"Nie znaleziono rozdziału (ChapterZone) o Id={chapter.Id}.");

                tracked.UnitRegionId = chapter.UnitRegionId;
                tracked.Name = chapter.Name.Trim();
                tracked.Description = chapter.Description;
                tracked.OrderIndex = chapter.OrderIndex;
                tracked.CurriculumNodeId = chapter.CurriculumNodeId;
                tracked.EnforceLinearOrder = chapter.EnforceLinearOrder;
                tracked.UpdatedAt = now;
                chapter = tracked;
            }

            _db.SaveChanges();
            return chapter;
        }

        public void DeleteChapterZone(int chapterZoneId)
        {
            var tracked = _db.ChapterZones.Find(chapterZoneId);
            if (tracked != null)
            {
                _db.ChapterZones.Remove(tracked);
                _db.SaveChanges();
            }
        }

        public TopicOutpost SaveTopicOutpost(TopicOutpost topic)
        {
            var now = DateTime.UtcNow;
            if (topic.Id == 0)
            {
                if (topic.SyncId == Guid.Empty) topic.SyncId = Guid.NewGuid();
                topic.CreatedAt = now;
                topic.UpdatedAt = now;
                _db.TopicOutposts.Add(topic);
            }
            else
            {
                var tracked = _db.TopicOutposts.Find(topic.Id)
                    ?? throw new InvalidOperationException($"Nie znaleziono tematu (TopicOutpost) o Id={topic.Id}.");

                tracked.ChapterZoneId = topic.ChapterZoneId;
                tracked.Name = topic.Name.Trim();
                tracked.Description = topic.Description;
                tracked.OrderIndex = topic.OrderIndex;
                tracked.EstimatedMinutes = topic.EstimatedMinutes;
                tracked.CurriculumNodeId = topic.CurriculumNodeId;
                tracked.UpdatedAt = now;
                topic = tracked;
            }

            _db.SaveChanges();
            return topic;
        }

        public void DeleteTopicOutpost(int topicOutpostId)
        {
            var tracked = _db.TopicOutposts.Find(topicOutpostId);
            if (tracked != null)
            {
                _db.TopicOutposts.Remove(tracked);
                _db.SaveChanges();
            }
        }

        public List<Competency> GetAllCompetencies(int? unitRegionId = null, int? topicOutpostId = null)
        {
            _db.ChangeTracker.Clear();

            IQueryable<Competency> query = _db.Competencies
                .Include(c => c.TopicOutpost)
                    .ThenInclude(t => t.ChapterZone)
                        .ThenInclude(cz => cz.UnitRegion);

            if (topicOutpostId.HasValue)
            {
                query = query.Where(c => c.TopicOutpostId == topicOutpostId.Value);
            }
            else if (unitRegionId.HasValue)
            {
                query = query.Where(c => c.TopicOutpost.ChapterZone.UnitRegionId == unitRegionId.Value);
            }

            return query
                .OrderBy(c => c.TopicOutpost.ChapterZone.UnitRegion.OrderIndex)
                .ThenBy(c => c.TopicOutpost.ChapterZone.OrderIndex)
                .ThenBy(c => c.TopicOutpost.OrderIndex)
                .ThenBy(c => c.DifficultyLevel)
                .ThenBy(c => c.Code)
                .ToList();
        }

        public Competency SaveCompetency(Competency competency)
        {
            var now = DateTime.UtcNow;
            string normalizedCode = competency.Code.Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(normalizedCode))
            {
                throw new ArgumentException("Kod kompetencji (Code) nie może być pusty.", nameof(competency));
            }

            bool codeExists = _db.Competencies.Any(c => c.Code == normalizedCode && c.Id != competency.Id);
            if (codeExists)
            {
                throw new InvalidOperationException($"Kompetencja o kodzie '{normalizedCode}' już istnieje.");
            }

            if (competency.Id == 0)
            {
                if (competency.SyncId == Guid.Empty) competency.SyncId = Guid.NewGuid();
                competency.Code = normalizedCode;
                competency.Name = competency.Name.Trim();
                competency.CreatedAt = now;
                competency.UpdatedAt = now;
                _db.Competencies.Add(competency);
            }
            else
            {
                var tracked = _db.Competencies.Find(competency.Id)
                    ?? throw new InvalidOperationException($"Nie znaleziono kompetencji o Id={competency.Id}.");

                tracked.Code = normalizedCode;
                tracked.Name = competency.Name.Trim();
                tracked.Description = competency.Description;
                tracked.TopicOutpostId = competency.TopicOutpostId;
                tracked.DifficultyLevel = competency.DifficultyLevel;
                tracked.IsExamPriority = competency.IsExamPriority;
                tracked.UpdatedAt = now;
                competency = tracked;
            }

            _db.SaveChanges();
            return competency;
        }

        public void DeleteCompetency(int competencyId)
        {
            var tracked = _db.Competencies.Find(competencyId);
            if (tracked != null)
            {
                _db.Competencies.Remove(tracked);
                _db.SaveChanges();
            }
        }

        /// <summary>
        /// Synchronizuje chronologiczny OrderIndex (1:1 z Rozkładem Materiałów) dla wszystkich
        /// istniejących działów, rozdziałów i tematów powiązanych przez CurriculumNodeId.
        /// </summary>
        public int SyncOrderIndexesFromCurriculumNodes()
        {
            var nodes = _db.CurriculumNodes.ToList();
            if (!nodes.Any()) return 0;

            var normalizedOrderByNodeId = new Dictionary<int, int>();
            var roots = nodes
                .Where(n => n.Level == 0 || n.ParentId == null)
                .OrderBy(n => n.OrderIndex)
                .ThenBy(n => n.Id)
                .ToList();

            for (int rIdx = 0; rIdx < roots.Count; rIdx++)
            {
                var root = roots[rIdx];
                normalizedOrderByNodeId[root.Id] = rIdx;

                var chapters = nodes
                    .Where(n => n.ParentId == root.Id)
                    .OrderBy(n => n.OrderIndex)
                    .ThenBy(n => n.Id)
                    .ToList();

                for (int cIdx = 0; cIdx < chapters.Count; cIdx++)
                {
                    var ch = chapters[cIdx];
                    normalizedOrderByNodeId[ch.Id] = cIdx;

                    var topics = nodes
                        .Where(n => n.ParentId == ch.Id)
                        .OrderBy(n => n.OrderIndex)
                        .ThenBy(n => n.Id)
                        .ToList();

                    for (int tIdx = 0; tIdx < topics.Count; tIdx++)
                    {
                        normalizedOrderByNodeId[topics[tIdx].Id] = tIdx;
                    }
                }
            }

            var now = DateTime.UtcNow;
            int updatedCount = 0;

            foreach (var region in _db.UnitRegions.Where(u => u.CurriculumNodeId != null).ToList())
            {
                if (normalizedOrderByNodeId.TryGetValue(region.CurriculumNodeId!.Value, out int newOrder) && region.OrderIndex != newOrder)
                {
                    region.OrderIndex = newOrder;
                    region.UpdatedAt = now;
                    updatedCount++;
                }
            }

            foreach (var chapter in _db.ChapterZones.Where(c => c.CurriculumNodeId != null).ToList())
            {
                if (normalizedOrderByNodeId.TryGetValue(chapter.CurriculumNodeId!.Value, out int newOrder) && chapter.OrderIndex != newOrder)
                {
                    chapter.OrderIndex = newOrder;
                    chapter.UpdatedAt = now;
                    updatedCount++;
                }
            }

            foreach (var topic in _db.TopicOutposts.Where(t => t.CurriculumNodeId != null).ToList())
            {
                if (normalizedOrderByNodeId.TryGetValue(topic.CurriculumNodeId!.Value, out int newOrder) && topic.OrderIndex != newOrder)
                {
                    topic.OrderIndex = newOrder;
                    topic.UpdatedAt = now;
                    updatedCount++;
                }
            }

            if (updatedCount > 0)
            {
                _db.SaveChanges();
            }

            return updatedCount;
        }

        /// <summary>
        /// Bezpiecznie usuwa puste duplikaty UnitRegion (0 kompetencji, 0 misji, 0 sesji Areny, 0 ekspedycji),
        /// jeśli dla tego samego CurriculumNodeId istnieje już inny (kanoniczny) dział.
        /// Nigdy nie usuwa działu zawierającego kompetencje, misje, wyniki Areny ani ekspedycje.
        /// </summary>
        public int CleanupEmptyDuplicateUnitRegions()
        {
            _db.ChangeTracker.Clear();

            var allRegions = _db.UnitRegions
                .Include(u => u.ChapterZones)
                    .ThenInclude(c => c.TopicOutposts)
                        .ThenInclude(t => t.Competencies)
                .Include(u => u.ChapterZones)
                    .ThenInclude(c => c.TopicOutposts)
                        .ThenInclude(t => t.Missions)
                .Where(u => u.CurriculumNodeId != null)
                .ToList();

            if (allRegions.Count <= 1) return 0;

            var arenaCounts = _db.ArenaSessions
                .GroupBy(a => a.UnitRegionId)
                .ToDictionary(g => g.Key, g => g.Count());
            var expCounts = _db.ClassExpeditions
                .GroupBy(e => e.UnitRegionId)
                .ToDictionary(g => g.Key, g => g.Count());

            var groups = allRegions
                .GroupBy(u => u.CurriculumNodeId!.Value)
                .Where(g => g.Count() > 1)
                .ToList();

            if (!groups.Any()) return 0;

            int removedCount = 0;

            foreach (var group in groups)
            {
                var scored = group.Select(u =>
                {
                    int compCount = u.ChapterZones.SelectMany(c => c.TopicOutposts).Sum(t => t.Competencies.Count);
                    int missionCount = u.ChapterZones.SelectMany(c => c.TopicOutposts).Sum(t => t.Missions.Count);
                    int arenaCount = arenaCounts.TryGetValue(u.Id, out var ac) ? ac : 0;
                    int expCount = expCounts.TryGetValue(u.Id, out var ec) ? ec : 0;
                    int richness = missionCount * 100 + compCount * 10 + arenaCount * 5 + expCount * 2 + (u.SummaryWrittenWorkId.HasValue ? 1 : 0);
                    bool isEmpty = compCount == 0 && missionCount == 0 && arenaCount == 0 && expCount == 0;
                    return new { Region = u, Richness = richness, IsEmpty = isEmpty };
                })
                .OrderByDescending(x => x.Richness)
                .ThenBy(x => x.Region.SchoolClassId.HasValue ? 1 : 0) // Preferuj globalny przy remisie
                .ThenBy(x => x.Region.Id)
                .ToList();

                var canonical = scored[0].Region;

                foreach (var candidate in scored.Skip(1))
                {
                    if (!candidate.IsEmpty) continue;

                    // Zabezpiecz lub usuń zdublowane materiały PDF podpięte do usuwanego pustego działu
                    var dupPdfs = _db.PdfMaterials.Where(p => p.UnitRegionId == candidate.Region.Id).ToList();
                    foreach (var pdf in dupPdfs)
                    {
                        bool hasCanonicalCopy = pdf.TopicFileId.HasValue && _db.PdfMaterials.Any(p =>
                            p.Id != pdf.Id &&
                            p.TopicFileId == pdf.TopicFileId &&
                            (p.UnitRegionId == canonical.Id || p.SchoolClassId == null));

                        if (hasCanonicalCopy)
                        {
                            _db.PdfMaterials.Remove(pdf);
                        }
                        else
                        {
                            pdf.UnitRegionId = canonical.Id;
                            pdf.ChapterZoneId = null;
                            pdf.TopicOutpostId = null;
                        }
                    }

                    _db.UnitRegions.Remove(candidate.Region);
                    removedCount++;
                }
            }

            if (removedCount > 0)
            {
                _db.SaveChanges();
            }

            return removedCount;
        }

        /// <summary>
        /// Idempotentnie importuje istniejące drzewo Rozkładu Materiału (CurriculumNodes + TopicFiles)
        /// do struktury Atlasu ORAZ aktualizuje OrderIndex już istniejących działów, rozdziałów i tematów (1:1 z Rozkładem).
        /// Nie dubluje działów, które istnieją już dla wybranej klasy lub w zakresie globalnym (SchoolClassId == null).
        /// </summary>
        public (int regionsAdded, int chaptersAdded, int topicsAdded, int pdfsAdded) BootstrapFromCurriculumNodes(int? schoolClassId = null)
        {
            // Najpierw bezpiecznie czyścimy ewentualne historyczne puste duplikaty
            CleanupEmptyDuplicateUnitRegions();

            var nodes = _db.CurriculumNodes.Include(n => n.Files).ToList();
            var now = DateTime.UtcNow;

            int regionsAdded = 0, chaptersAdded = 0, topicsAdded = 0, pdfsAdded = 0;

            // Szukamy istniejących działów zarówno dla wybranej klasy, jak i w zakresie globalnym (SchoolClassId == null),
            // aby import dla konkretnej klasy nigdy nie tworzył duplikatu działu istniejącego już globalnie.
            var candidateRegions = _db.UnitRegions
                .Where(u => u.CurriculumNodeId != null && (u.SchoolClassId == schoolClassId || u.SchoolClassId == null))
                .ToList();

            var existingRegions = candidateRegions
                .GroupBy(u => u.CurriculumNodeId!.Value)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderBy(u => u.SchoolClassId == schoolClassId ? 0 : 1).ThenBy(u => u.Id).First());

            var roots = nodes.Where(n => n.Level == 0 || n.ParentId == null).OrderBy(n => n.OrderIndex).ThenBy(n => n.Id).ToList();
            for (int rIdx = 0; rIdx < roots.Count; rIdx++)
            {
                var root = roots[rIdx];
                if (!existingRegions.TryGetValue(root.Id, out var region))
                {
                    region = new UnitRegion
                    {
                        SyncId = Guid.NewGuid(),
                        Name = root.Name,
                        OrderIndex = rIdx,
                        SchoolClassId = schoolClassId,
                        CurriculumNodeId = root.Id,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    _db.UnitRegions.Add(region);
                    _db.SaveChanges();
                    existingRegions[root.Id] = region;
                    regionsAdded++;
                }
                else if (region.OrderIndex != rIdx)
                {
                    region.OrderIndex = rIdx;
                    region.UpdatedAt = now;
                }

                var existingChapters = _db.ChapterZones
                    .Where(c => c.UnitRegionId == region.Id && c.CurriculumNodeId != null)
                    .ToList()
                    .GroupBy(c => c.CurriculumNodeId!.Value)
                    .ToDictionary(g => g.Key, g => g.OrderBy(c => c.Id).First());

                var childNodes = nodes.Where(n => n.ParentId == root.Id).OrderBy(n => n.OrderIndex).ThenBy(n => n.Id).ToList();
                for (int cIdx = 0; cIdx < childNodes.Count; cIdx++)
                {
                    var chNode = childNodes[cIdx];
                    if (!existingChapters.TryGetValue(chNode.Id, out var chapter))
                    {
                        chapter = new ChapterZone
                        {
                            SyncId = Guid.NewGuid(),
                            UnitRegionId = region.Id,
                            Name = chNode.Name,
                            OrderIndex = cIdx,
                            CurriculumNodeId = chNode.Id,
                            CreatedAt = now,
                            UpdatedAt = now
                        };
                        _db.ChapterZones.Add(chapter);
                        _db.SaveChanges();
                        existingChapters[chNode.Id] = chapter;
                        chaptersAdded++;
                    }
                    else if (chapter.OrderIndex != cIdx)
                    {
                        chapter.OrderIndex = cIdx;
                        chapter.UpdatedAt = now;
                    }

                    var existingTopics = _db.TopicOutposts
                        .Where(t => t.ChapterZoneId == chapter.Id && t.CurriculumNodeId != null)
                        .ToList()
                        .GroupBy(t => t.CurriculumNodeId!.Value)
                        .ToDictionary(g => g.Key, g => g.OrderBy(t => t.Id).First());

                    var topicNodes = nodes.Where(n => n.ParentId == chNode.Id).OrderBy(n => n.OrderIndex).ThenBy(n => n.Id).ToList();
                    for (int tIdx = 0; tIdx < topicNodes.Count; tIdx++)
                    {
                        var tpNode = topicNodes[tIdx];
                        if (!existingTopics.TryGetValue(tpNode.Id, out var outpost))
                        {
                            outpost = new TopicOutpost
                            {
                                SyncId = Guid.NewGuid(),
                                ChapterZoneId = chapter.Id,
                                Name = tpNode.Name,
                                OrderIndex = tIdx,
                                EstimatedMinutes = tpNode.Hours.HasValue ? tpNode.Hours.Value * 45 : null,
                                CurriculumNodeId = tpNode.Id,
                                CreatedAt = now,
                                UpdatedAt = now
                            };
                            _db.TopicOutposts.Add(outpost);
                            _db.SaveChanges();
                            existingTopics[tpNode.Id] = outpost;
                            topicsAdded++;
                        }
                        else if (outpost.OrderIndex != tIdx)
                        {
                            outpost.OrderIndex = tIdx;
                            outpost.UpdatedAt = now;
                        }

                        if (tpNode.Files != null)
                        {
                            foreach (var file in tpNode.Files.Where(f => string.Equals(f.FileType, "Task", StringComparison.OrdinalIgnoreCase)))
                            {
                                bool pdfExists = _db.PdfMaterials.Any(p =>
                                    p.TopicFileId == file.Id &&
                                    (p.SchoolClassId == schoolClassId || p.SchoolClassId == null));
                                if (!pdfExists)
                                {
                                    _db.PdfMaterials.Add(new PdfMaterial
                                    {
                                        SyncId = Guid.NewGuid(),
                                        Title = System.IO.Path.GetFileNameWithoutExtension(file.FileName),
                                        FileName = file.FileName,
                                        LocalFilePath = file.FilePath,
                                        UnitRegionId = region.Id,
                                        ChapterZoneId = chapter.Id,
                                        TopicOutpostId = outpost.Id,
                                        SchoolClassId = region.SchoolClassId,
                                        TopicFileId = file.Id,
                                        IsPublished = true,
                                        CreatedAt = now,
                                        UpdatedAt = now
                                    });
                                    pdfsAdded++;
                                }
                            }
                        }
                    }
                }
            }

            _db.SaveChanges();
            SyncOrderIndexesFromCurriculumNodes();
            return (regionsAdded, chaptersAdded, topicsAdded, pdfsAdded);
        }

        // =====================================================================
        // 2. RELACJE M:N: WrittenWorkTask <-> Competency oraz WorkTemplateTask <-> Competency
        // =====================================================================

        public List<WrittenWorkTaskCompetency> GetWrittenWorkTaskCompetencies(int writtenWorkTaskId)
        {
            _db.ChangeTracker.Clear();
            return _db.WrittenWorkTaskCompetencies
                .Include(x => x.Competency)
                .Where(x => x.WrittenWorkTaskId == writtenWorkTaskId)
                .OrderByDescending(x => x.IsPrimary)
                .ThenBy(x => x.Competency.Code)
                .ToList();
        }

        /// <summary>
        /// Zapisuje komplet tagów kompetencji (M:N) dla pojedynczego zadania pracy pisemnej.
        /// Zachowuje istniejące SyncId dla nieusuniętych powiązań, dzięki czemu synchronizacja z chmurą jest czysta.
        /// </summary>
        public void SetWrittenWorkTaskCompetencies(int writtenWorkTaskId, IEnumerable<TaskCompetencyTagInput> tags)
        {
            var desired = (tags ?? Enumerable.Empty<TaskCompetencyTagInput>())
                .GroupBy(t => t.CompetencyId)
                .Select(g => g.First())
                .ToList();

            var existing = _db.WrittenWorkTaskCompetencies
                .Where(x => x.WrittenWorkTaskId == writtenWorkTaskId)
                .ToList();

            var now = DateTime.UtcNow;
            var desiredIds = desired.Select(d => d.CompetencyId).ToHashSet();

            // Usuwanie odpiętych kompetencji
            var toRemove = existing.Where(x => !desiredIds.Contains(x.CompetencyId)).ToList();
            if (toRemove.Any())
            {
                _db.WrittenWorkTaskCompetencies.RemoveRange(toRemove);
            }

            // Aktualizacja istniejących i dodawanie nowych
            foreach (var tag in desired)
            {
                var current = existing.FirstOrDefault(x => x.CompetencyId == tag.CompetencyId);
                if (current != null)
                {
                    if (current.DifficultyLevel != tag.DifficultyLevel || current.IsPrimary != tag.IsPrimary)
                    {
                        current.DifficultyLevel = tag.DifficultyLevel;
                        current.IsPrimary = tag.IsPrimary;
                        current.UpdatedAt = now;
                    }
                }
                else
                {
                    _db.WrittenWorkTaskCompetencies.Add(new WrittenWorkTaskCompetency
                    {
                        SyncId = Guid.NewGuid(),
                        WrittenWorkTaskId = writtenWorkTaskId,
                        CompetencyId = tag.CompetencyId,
                        DifficultyLevel = tag.DifficultyLevel,
                        IsPrimary = tag.IsPrimary,
                        UpdatedAt = now
                    });
                }
            }

            _db.SaveChanges();
        }

        public void SetWorkTemplateTaskCompetencies(int workTemplateTaskId, IEnumerable<TaskCompetencyTagInput> tags)
        {
            var desired = (tags ?? Enumerable.Empty<TaskCompetencyTagInput>())
                .GroupBy(t => t.CompetencyId)
                .Select(g => g.First())
                .ToList();

            var existing = _db.WorkTemplateTaskCompetencies
                .Where(x => x.WorkTemplateTaskId == workTemplateTaskId)
                .ToList();

            var now = DateTime.UtcNow;
            var desiredIds = desired.Select(d => d.CompetencyId).ToHashSet();

            var toRemove = existing.Where(x => !desiredIds.Contains(x.CompetencyId)).ToList();
            if (toRemove.Any())
            {
                _db.WorkTemplateTaskCompetencies.RemoveRange(toRemove);
            }

            foreach (var tag in desired)
            {
                var current = existing.FirstOrDefault(x => x.CompetencyId == tag.CompetencyId);
                if (current != null)
                {
                    current.DifficultyLevel = tag.DifficultyLevel;
                    current.IsPrimary = tag.IsPrimary;
                    current.UpdatedAt = now;
                }
                else
                {
                    _db.WorkTemplateTaskCompetencies.Add(new WorkTemplateTaskCompetency
                    {
                        SyncId = Guid.NewGuid(),
                        WorkTemplateTaskId = workTemplateTaskId,
                        CompetencyId = tag.CompetencyId,
                        DifficultyLevel = tag.DifficultyLevel,
                        IsPrimary = tag.IsPrimary,
                        UpdatedAt = now
                    });
                }
            }

            _db.SaveChanges();
        }

        /// <summary>
        /// Kopiuje tagi kompetencji z zadań szablonu (WorkTemplate) do nowo utworzonej pracy pisemnej (WrittenWork).
        /// </summary>
        public int CopyTemplateCompetenciesToWork(int workTemplateId, int writtenWorkId)
        {
            var templateTasks = _db.WorkTemplateTasks
                .Include(t => t.TaskCompetencies)
                .Where(t => t.WorkTemplateId == workTemplateId)
                .ToList();

            var workTasks = _db.WrittenWorkTasks
                .Where(t => t.WrittenWorkId == writtenWorkId)
                .ToList();

            int copiedCount = 0;
            foreach (var wt in workTasks)
            {
                string wtGroup = string.IsNullOrEmpty(wt.GroupName) ? "A" : wt.GroupName;
                var match = templateTasks.FirstOrDefault(tt =>
                    tt.TaskNumber == wt.TaskNumber &&
                    (string.IsNullOrEmpty(tt.GroupName) ? "A" : tt.GroupName) == wtGroup);

                if (match == null || !match.TaskCompetencies.Any()) continue;

                var inputs = match.TaskCompetencies
                    .Select(tc => new TaskCompetencyTagInput(tc.CompetencyId, tc.DifficultyLevel, tc.IsPrimary))
                    .ToList();

                SetWrittenWorkTaskCompetencies(wt.Id, inputs);
                copiedCount += inputs.Count;
            }

            return copiedCount;
        }

        // =====================================================================
        // 3. MATERIAŁY PDF, MISJE (TYPY A/B/C) I ZADANIA MISJI + LATARNIA
        // =====================================================================

        public List<PdfMaterial> GetPdfMaterials(int? schoolClassId = null, int? unitRegionId = null)
        {
            _db.ChangeTracker.Clear();
            IQueryable<PdfMaterial> query = _db.PdfMaterials
                .Include(p => p.UnitRegion)
                .Include(p => p.ChapterZone)
                .Include(p => p.TopicOutpost)
                .Include(p => p.Competency)
                .Include(p => p.TopicFile);

            if (schoolClassId.HasValue)
            {
                query = query.Where(p => p.SchoolClassId == null || p.SchoolClassId == schoolClassId.Value);
            }
            if (unitRegionId.HasValue)
            {
                query = query.Where(p => p.UnitRegionId == unitRegionId.Value);
            }

            return query.OrderByDescending(p => p.CreatedAt).ToList();
        }

        /// <summary>
        /// Odnajduje lokalną ścieżkę pliku PDF na dysku na podstawie PdfMaterial.LocalFilePath,
        /// powiązanego TopicFile.FilePath oraz nazwy pliku (przez PdfFileResolver).
        /// </summary>
        public static string? ResolveLocalPdfPath(PdfMaterial pdf)
        {
            if (pdf == null) return null;

            string? resolved = PdfFileResolver.ResolvePdfPath(pdf.LocalFilePath, pdf.FileName);
            if (!string.IsNullOrWhiteSpace(resolved) && System.IO.File.Exists(resolved))
            {
                return resolved;
            }

            if (pdf.TopicFile != null)
            {
                resolved = PdfFileResolver.ResolvePdfPath(
                    pdf.TopicFile.FilePath,
                    !string.IsNullOrWhiteSpace(pdf.TopicFile.FileName) ? pdf.TopicFile.FileName : pdf.FileName);
                if (!string.IsNullOrWhiteSpace(resolved) && System.IO.File.Exists(resolved))
                {
                    return resolved;
                }
            }

            return null;
        }

        /// <summary>
        /// Lekkie, bezpieczne oszacowanie liczby stron w pliku PDF (używane, gdy PageCount nie było jeszcze ustawione).
        /// </summary>
        public static int? EstimatePdfPageCount(byte[] pdfBytes)
        {
            if (pdfBytes == null || pdfBytes.Length == 0) return null;
            try
            {
                string latin1 = System.Text.Encoding.Latin1.GetString(pdfBytes);
                var matches = System.Text.RegularExpressions.Regex.Matches(
                    latin1,
                    @"/Type\s*/Page(?![a-zA-Z])",
                    System.Text.RegularExpressions.RegexOptions.CultureInvariant);
                return matches.Count > 0 ? matches.Count : null;
            }
            catch
            {
                return null;
            }
        }

        public PdfMaterial SavePdfMaterial(PdfMaterial pdf)
        {
            var now = DateTime.UtcNow;
            if (pdf.Id == 0)
            {
                if (pdf.SyncId == Guid.Empty) pdf.SyncId = Guid.NewGuid();
                pdf.CreatedAt = now;
                pdf.UpdatedAt = now;
                _db.PdfMaterials.Add(pdf);
            }
            else
            {
                var tracked = _db.PdfMaterials.Find(pdf.Id)
                    ?? throw new InvalidOperationException($"Nie znaleziono materiału PDF o Id={pdf.Id}.");

                tracked.Title = pdf.Title.Trim();
                tracked.FileName = pdf.FileName.Trim();
                tracked.LocalFilePath = pdf.LocalFilePath;
                tracked.CloudStorageUrl = pdf.CloudStorageUrl;
                tracked.PageCount = pdf.PageCount;
                tracked.UnitRegionId = pdf.UnitRegionId;
                tracked.ChapterZoneId = pdf.ChapterZoneId;
                tracked.TopicOutpostId = pdf.TopicOutpostId;
                tracked.CompetencyId = pdf.CompetencyId;
                tracked.SchoolClassId = pdf.SchoolClassId;
                tracked.TopicFileId = pdf.TopicFileId;
                tracked.IsPublished = pdf.IsPublished;
                tracked.UpdatedAt = now;
                pdf = tracked;
            }

            _db.SaveChanges();
            return pdf;
        }

        public void DeletePdfMaterial(int pdfMaterialId)
        {
            var tracked = _db.PdfMaterials.Find(pdfMaterialId);
            if (tracked != null)
            {
                _db.PdfMaterials.Remove(tracked);
                _db.SaveChanges();
            }
        }

        public Mission? GetMissionWithTasks(int missionId)
        {
            _db.ChangeTracker.Clear();
            var mission = _db.Missions
                .Include(m => m.TopicOutpost)
                .Include(m => m.Competency)
                .Include(m => m.PdfMaterial)
                .Include(m => m.Tasks)
                .FirstOrDefault(m => m.Id == missionId);

            if (mission != null)
            {
                mission.Tasks = mission.Tasks.OrderBy(t => t.OrderIndex).ThenBy(t => t.Id).ToList();
            }
            return mission;
        }

        public Mission SaveMission(Mission mission)
        {
            if (mission.PageFrom.HasValue && mission.PageTo.HasValue && mission.PageFrom.Value > mission.PageTo.Value)
            {
                throw new ArgumentException("PageFrom nie może być większe niż PageTo.");
            }

            var now = DateTime.UtcNow;
            if (mission.Id == 0)
            {
                if (mission.SyncId == Guid.Empty) mission.SyncId = Guid.NewGuid();
                mission.CreatedAt = now;
                mission.UpdatedAt = now;
                _db.Missions.Add(mission);
            }
            else
            {
                var tracked = _db.Missions.Find(mission.Id)
                    ?? throw new InvalidOperationException($"Nie znaleziono misji o Id={mission.Id}.");

                tracked.Title = mission.Title.Trim();
                tracked.Description = mission.Description;
                tracked.MissionType = mission.MissionType;
                tracked.DifficultyLevel = mission.DifficultyLevel;
                tracked.TopicOutpostId = mission.TopicOutpostId;
                tracked.CompetencyId = mission.CompetencyId;
                tracked.PdfMaterialId = mission.PdfMaterialId;
                tracked.PageFrom = mission.PageFrom;
                tracked.PageTo = mission.PageTo;
                tracked.IsOnExam = mission.IsOnExam;
                tracked.OrderIndex = mission.OrderIndex;
                tracked.IsPublished = mission.IsPublished;
                tracked.UpdatedAt = now;
                mission = tracked;
            }

            _db.SaveChanges();
            return mission;
        }

        public void DeleteMission(int missionId)
        {
            var tracked = _db.Missions.Find(missionId);
            if (tracked != null)
            {
                _db.Missions.Remove(tracked);
                _db.SaveChanges();
            }
        }

        public MissionTask SaveMissionTask(MissionTask task)
        {
            var now = DateTime.UtcNow;
            if (task.Id == 0)
            {
                if (task.SyncId == Guid.Empty) task.SyncId = Guid.NewGuid();
                task.CreatedAt = now;
                task.UpdatedAt = now;
                _db.MissionTasks.Add(task);
            }
            else
            {
                var tracked = _db.MissionTasks.Find(task.Id)
                    ?? throw new InvalidOperationException($"Nie znaleziono zadania misji o Id={task.Id}.");

                tracked.MissionId = task.MissionId;
                tracked.OrderIndex = task.OrderIndex;
                tracked.TaskFormat = task.TaskFormat;
                tracked.Prompt = task.Prompt;
                tracked.PdfTaskReference = task.PdfTaskReference;
                tracked.ExpectedAnswer = task.ExpectedAnswer;
                tracked.NumericTolerance = task.NumericTolerance;
                tracked.PayloadJson = task.PayloadJson;
                tracked.HintLevel1_Direction = task.HintLevel1_Direction;
                tracked.HintLevel2_FormulaOrStep = task.HintLevel2_FormulaOrStep;
                tracked.HintLevel3_WorkedExample = task.HintLevel3_WorkedExample;
                tracked.MicroCheckJson = task.MicroCheckJson;
                tracked.MaxPoints = task.MaxPoints;
                tracked.UpdatedAt = now;
                task = tracked;
            }

            _db.SaveChanges();
            return task;
        }

        public void DeleteMissionTask(int missionTaskId)
        {
            var tracked = _db.MissionTasks.Find(missionTaskId);
            if (tracked != null)
            {
                _db.MissionTasks.Remove(tracked);
                _db.SaveChanges();
            }
        }

        public static string SerializePayload<T>(T payload) =>
            JsonSerializer.Serialize(payload, PayloadJsonOptions);

        public static T? DeserializePayload<T>(string? payloadJson) =>
            string.IsNullOrWhiteSpace(payloadJson)
                ? default
                : JsonSerializer.Deserialize<T>(payloadJson, PayloadJsonOptions);

        // =====================================================================
        // 4. ZAMRAŻANIE DZIAŁÓW (UnitRegion -> StudentCompetencyState.IsFrozen)
        // =====================================================================

        /// <summary>
        /// Sprawdza wszystkie działy, dla których nadeszła data zamrożenia (FreezeAtDate lub DateWritten sprawdzianu),
        /// utrwala flagę IsFrozen i propaguje zamrożenie na stany kompetencji uczniów w tym dziale.
        /// </summary>
        public (int regionsFrozen, int statesFrozen) EvaluateAndFreezeDueRegions(DateTime? utcNow = null)
        {
            var now = (utcNow ?? DateTime.UtcNow).ToUniversalTime();
            var todayLocal = now.ToLocalTime().Date;

            var regions = _db.UnitRegions
                .Include(u => u.SummaryWrittenWork)
                .Include(u => u.ChapterZones)
                    .ThenInclude(cz => cz.TopicOutposts)
                        .ThenInclude(t => t.Competencies)
                .ToList();

            int regionsFrozen = 0;
            int statesFrozen = 0;

            foreach (var region in regions)
            {
                bool shouldBeFrozen = region.IsFrozen
                    || (region.FreezeAtDate.HasValue && now >= region.FreezeAtDate.Value.ToUniversalTime())
                    || (region.SummaryWrittenWork?.DateWritten != null && todayLocal > region.SummaryWrittenWork.DateWritten.Value.Date);

                if (!shouldBeFrozen) continue;

                if (!region.IsFrozen)
                {
                    region.IsFrozen = true;
                    region.FreezeAtDate ??= region.SummaryWrittenWork?.DateWritten?.ToUniversalTime() ?? now;
                    region.UpdatedAt = now;
                    regionsFrozen++;
                }

                var competencyIds = region.ChapterZones
                    .SelectMany(cz => cz.TopicOutposts)
                    .SelectMany(t => t.Competencies)
                    .Select(c => c.Id)
                    .Distinct()
                    .ToList();

                if (!competencyIds.Any()) continue;

                IQueryable<StudentCompetencyState> stateQuery = _db.StudentCompetencyStates
                    .Include(s => s.Student)
                    .Where(s => competencyIds.Contains(s.CompetencyId) && !s.IsFrozen);

                if (region.SchoolClassId.HasValue)
                {
                    stateQuery = stateQuery.Where(s => s.Student.SchoolClassId == region.SchoolClassId.Value);
                }

                var statesToFreeze = stateQuery.ToList();
                foreach (var st in statesToFreeze)
                {
                    st.IsFrozen = true;
                    st.FrozenAt ??= region.FreezeAtDate ?? now;
                    st.UpdatedAt = now;
                    statesFrozen++;
                }
            }

            if (regionsFrozen > 0 || statesFrozen > 0)
            {
                _db.SaveChanges();
            }

            return (regionsFrozen, statesFrozen);
        }

        public int SetUnitRegionFrozen(int unitRegionId, bool isFrozen, DateTime? freezeAtDate = null)
        {
            var region = _db.UnitRegions
                .Include(u => u.ChapterZones)
                    .ThenInclude(cz => cz.TopicOutposts)
                        .ThenInclude(t => t.Competencies)
                .FirstOrDefault(u => u.Id == unitRegionId)
                ?? throw new InvalidOperationException($"Nie znaleziono działu o Id={unitRegionId}.");

            var now = DateTime.UtcNow;
            region.IsFrozen = isFrozen;
            if (freezeAtDate.HasValue)
            {
                region.FreezeAtDate = freezeAtDate.Value.ToUniversalTime();
            }
            else if (isFrozen && !region.FreezeAtDate.HasValue)
            {
                region.FreezeAtDate = now;
            }
            region.UpdatedAt = now;

            var competencyIds = region.ChapterZones
                .SelectMany(cz => cz.TopicOutposts)
                .SelectMany(t => t.Competencies)
                .Select(c => c.Id)
                .Distinct()
                .ToList();

            int updatedStates = 0;
            if (competencyIds.Any())
            {
                IQueryable<StudentCompetencyState> stateQuery = _db.StudentCompetencyStates
                    .Include(s => s.Student)
                    .Where(s => competencyIds.Contains(s.CompetencyId));

                if (region.SchoolClassId.HasValue)
                {
                    stateQuery = stateQuery.Where(s => s.Student.SchoolClassId == region.SchoolClassId.Value);
                }

                foreach (var st in stateQuery.ToList())
                {
                    if (st.IsFrozen != isFrozen)
                    {
                        st.IsFrozen = isFrozen;
                        st.FrozenAt = isFrozen ? (region.FreezeAtDate ?? now) : null;
                        st.UpdatedAt = now;
                        updatedStates++;
                    }
                }
            }

            _db.SaveChanges();
            return updatedStates;
        }

        // =====================================================================
        // 5. ODCZYT POSTĘPU UCZNIÓW (SINGLE SOURCE OF TRUTH = SUPABASE / MATAPP API)
        //    GradebookApp NIE przelicza osobno stanów 0-5, SRS ani snapshotów tygodniowych,
        //    aby wyeliminować ryzyko rozjazdu wzorów między C# a TypeScriptem.
        // =====================================================================

        public List<StudentCompetencyState> GetStudentCompetencyStates(int studentId, int? unitRegionId = null)
        {
            _db.ChangeTracker.Clear();
            IQueryable<StudentCompetencyState> query = _db.StudentCompetencyStates
                .Include(s => s.Competency)
                    .ThenInclude(c => c.TopicOutpost)
                        .ThenInclude(t => t.ChapterZone);

            query = query.Where(s => s.StudentId == studentId);
            if (unitRegionId.HasValue)
            {
                query = query.Where(s => s.Competency.TopicOutpost.ChapterZone.UnitRegionId == unitRegionId.Value);
            }

            return query.OrderBy(s => s.Competency.Code).ToList();
        }

        public List<StudentCompetencyState> GetClassCompetencyStates(int schoolClassId, int? unitRegionId = null)
        {
            _db.ChangeTracker.Clear();
            IQueryable<StudentCompetencyState> query = _db.StudentCompetencyStates
                .Include(s => s.Student)
                .Include(s => s.Competency)
                    .ThenInclude(c => c.TopicOutpost)
                        .ThenInclude(t => t.ChapterZone)
                .Where(s => s.Student.SchoolClassId == schoolClassId);

            if (unitRegionId.HasValue)
            {
                query = query.Where(s => s.Competency.TopicOutpost.ChapterZone.UnitRegionId == unitRegionId.Value);
            }

            return query.ToList();
        }

        public List<StudentTaskAttempt> GetStudentTaskAttempts(int studentId, int? missionId = null, int limit = 100)
        {
            _db.ChangeTracker.Clear();
            IQueryable<StudentTaskAttempt> query = _db.StudentTaskAttempts
                .Include(a => a.Mission)
                .Include(a => a.MissionTask)
                .Where(a => a.StudentId == studentId);

            if (missionId.HasValue)
            {
                query = query.Where(a => a.MissionId == missionId.Value);
            }

            return query
                .OrderByDescending(a => a.AttemptedAt)
                .Take(Math.Clamp(limit, 1, 500))
                .ToList();
        }

        public List<WeeklyProgressSnapshot> GetClassWeeklySnapshots(int schoolClassId, DateTime? weekStartDate = null)
        {
            _db.ChangeTracker.Clear();
            IQueryable<WeeklyProgressSnapshot> query = _db.WeeklyProgressSnapshots
                .Include(s => s.Student)
                .Where(s => s.SchoolClassId == schoolClassId);

            if (weekStartDate.HasValue)
            {
                var target = weekStartDate.Value.Date;
                query = query.Where(s => s.WeekStartDate == target);
            }

            return query
                .OrderByDescending(s => s.WeekStartDate)
                .ThenByDescending(s => s.WeeklyPoints)
                .ToList();
        }

        // =====================================================================
        // 6. POLITYKA RODO KLASY (NAUCZYCIEL) I ODCZYT USTAWIEŃ UCZNIÓW
        // =====================================================================

        public ClassRankingSettings GetOrCreateClassRankingSettings(int schoolClassId)
        {
            var existing = _db.ClassRankingSettings.FirstOrDefault(x => x.SchoolClassId == schoolClassId);
            if (existing != null) return existing;

            var created = new ClassRankingSettings
            {
                SyncId = Guid.NewGuid(),
                SchoolClassId = schoolClassId,
                AllowedPrivacyMode = RankingPrivacyMode.AnonymousAlias,
                IsRankingEnabled = true,
                UpdatedAt = DateTime.UtcNow
            };
            _db.ClassRankingSettings.Add(created);
            _db.SaveChanges();
            return created;
        }

        public ClassRankingSettings UpdateClassRankingSettings(int schoolClassId, RankingPrivacyMode allowedMode, bool isEnabled)
        {
            var settings = GetOrCreateClassRankingSettings(schoolClassId);
            settings.AllowedPrivacyMode = allowedMode;
            settings.IsRankingEnabled = isEnabled;
            settings.UpdatedAt = DateTime.UtcNow;
            _db.SaveChanges();
            return settings;
        }

        public StudentRankingSettings? GetStudentRankingSettings(int studentId)
        {
            _db.ChangeTracker.Clear();
            return _db.StudentRankingSettings.FirstOrDefault(x => x.StudentId == studentId);
        }

        // =====================================================================
        // 7. ETAP 2: WYJĄTKI ŚCIEŻKI, ŻAR, BESTIARIUSZ, REKONESANS I TELEMETRIA
        // =====================================================================

        public StudentPathOverride SetStudentPathOverride(int studentId, int? unitRegionId, int? chapterZoneId, bool bypassLinearOrder, string? reason = null)
        {
            var existing = _db.StudentPathOverrides.FirstOrDefault(x =>
                x.StudentId == studentId && x.UnitRegionId == unitRegionId && x.ChapterZoneId == chapterZoneId);
            var now = DateTime.UtcNow;

            if (existing == null)
            {
                existing = new StudentPathOverride
                {
                    SyncId = Guid.NewGuid(),
                    StudentId = studentId,
                    UnitRegionId = unitRegionId,
                    ChapterZoneId = chapterZoneId,
                    BypassLinearOrder = bypassLinearOrder,
                    Reason = reason,
                    UpdatedAt = now
                };
                _db.StudentPathOverrides.Add(existing);
            }
            else
            {
                existing.BypassLinearOrder = bypassLinearOrder;
                existing.Reason = reason;
                existing.UpdatedAt = now;
            }

            _db.SaveChanges();
            return existing;
        }

        public List<StudentPathOverride> GetStudentPathOverrides(int? schoolClassId = null)
        {
            _db.ChangeTracker.Clear();
            IQueryable<StudentPathOverride> q = _db.StudentPathOverrides
                .Include(x => x.Student)
                .Include(x => x.UnitRegion)
                .Include(x => x.ChapterZone);
            if (schoolClassId.HasValue) q = q.Where(x => x.Student.SchoolClassId == schoolClassId.Value);
            return q.OrderBy(x => x.Student.JournalNumber).ToList();
        }

        public StudentEmber? GetStudentEmber(int studentId)
        {
            _db.ChangeTracker.Clear();
            return _db.StudentEmbers.FirstOrDefault(x => x.StudentId == studentId);
        }

        public List<StudentEmber> GetClassStudentEmbers(int schoolClassId)
        {
            _db.ChangeTracker.Clear();
            return _db.StudentEmbers
                .Include(x => x.Student)
                .Where(x => x.Student.SchoolClassId == schoolClassId)
                .ToList();
        }

        public List<StudentErrorTrap> GetStudentErrorTraps(int studentId, bool visibleInBestiaryOnly = true)
        {
            _db.ChangeTracker.Clear();
            IQueryable<StudentErrorTrap> q = _db.StudentErrorTraps
                .Include(x => x.Competency)
                .Where(x => x.StudentId == studentId);
            if (visibleInBestiaryOnly)
            {
                q = q.Where(x => x.ThreatScore >= 35.0 || x.WasEverActive || x.OccurrencesCount >= 2 || x.IsTamed);
            }
            return q
                .OrderBy(x => x.IsTamed)
                .ThenByDescending(x => x.ThreatScore)
                .ThenByDescending(x => x.RelapseCount)
                .ThenByDescending(x => x.OccurrencesCount)
                .ToList();
        }

        public List<StudentErrorTrap> GetClassStudentErrorTraps(int schoolClassId)
        {
            _db.ChangeTracker.Clear();
            return _db.StudentErrorTraps
                .Include(x => x.Student)
                .Include(x => x.Competency)
                .Where(x => x.Student.SchoolClassId == schoolClassId)
                .OrderBy(x => x.IsTamed)
                .ThenByDescending(x => x.ThreatScore)
                .ThenByDescending(x => x.RelapseCount)
                .ToList();
        }

        public RetakeRecon SaveRetakeRecon(RetakeRecon recon)
        {
            var now = DateTime.UtcNow;
            var existing = _db.RetakeRecons.FirstOrDefault(x => x.StudentId == recon.StudentId && x.WrittenWorkId == recon.WrittenWorkId);
            if (existing == null)
            {
                if (recon.SyncId == Guid.Empty) recon.SyncId = Guid.NewGuid();
                recon.CreatedAt = now;
                recon.UpdatedAt = now;
                _db.RetakeRecons.Add(recon);
                existing = recon;
            }
            else
            {
                existing.WeakCompetenciesJson = recon.WeakCompetenciesJson;
                existing.Status = recon.Status;
                existing.CompletedMissionsCount = recon.CompletedMissionsCount;
                existing.RequiredMissionsCount = recon.RequiredMissionsCount;
                existing.UpdatedAt = now;
            }

            _db.SaveChanges();
            return existing;
        }

        public List<RetakeRecon> GetRetakeRecons(int? schoolClassId = null, RetakeReconStatus? status = null)
        {
            _db.ChangeTracker.Clear();
            IQueryable<RetakeRecon> q = _db.RetakeRecons
                .Include(x => x.Student)
                .Include(x => x.WrittenWork);
            if (schoolClassId.HasValue) q = q.Where(x => x.Student.SchoolClassId == schoolClassId.Value);
            if (status.HasValue) q = q.Where(x => x.Status == status.Value);
            return q.OrderByDescending(x => x.UpdatedAt).ToList();
        }

        public List<StudentTelemetryFlag> GetClassTelemetryFlags(int schoolClassId, bool unreviewedOnly = false)
        {
            _db.ChangeTracker.Clear();
            IQueryable<StudentTelemetryFlag> q = _db.StudentTelemetryFlags
                .Include(x => x.Student)
                .Include(x => x.Mission)
                .Include(x => x.WrittenWork)
                .Where(x => x.Student.SchoolClassId == schoolClassId);
            if (unreviewedOnly) q = q.Where(x => !x.IsReviewedByTeacher);
            return q.OrderByDescending(x => x.DetectedAt).ToList();
        }

        public void MarkTelemetryFlagReviewed(int flagId, bool reviewed = true)
        {
            var flag = _db.StudentTelemetryFlags.Find(flagId);
            if (flag != null)
            {
                flag.IsReviewedByTeacher = reviewed;
                flag.UpdatedAt = DateTime.UtcNow;
                _db.SaveChanges();
            }
        }

        public void DeleteStudentPathOverride(int overrideId)
        {
            var ov = _db.StudentPathOverrides.Find(overrideId);
            if (ov != null)
            {
                _db.StudentPathOverrides.Remove(ov);
                _db.SaveChanges();
            }
        }

        // =====================================================================
        // 8. AUTOMATYCZNE GENEROWANIE REKONESANSU POPRAWKOWEGO (OPERACJA POWRÓT)
        // =====================================================================

        /// <summary>
        /// Analizuje wyniki prac pisemnych (StudentTaskScores + WrittenWorkTaskCompetency + zapisy na poprawy)
        /// i automatycznie tworzy / aktualizuje rekordy RetakeRecon dla uczniów, którzy stracili punkty
        /// na zadaniach otagowanych kompetencjami lub zapisali się na poprawę.
        /// </summary>
        public int GenerateOrRefreshRetakeReconsFromWrittenWorks(int? schoolClassId = null)
        {
            var worksQuery = _db.WrittenWorks
                .Include(w => w.SchoolClass)
                .Include(w => w.Tasks)
                    .ThenInclude(t => t.TaskCompetencies)
                        .ThenInclude(tc => tc.Competency)
                .Where(w => w.Tasks.Any(t => t.TaskCompetencies.Any()));

            if (schoolClassId.HasValue)
            {
                worksQuery = worksQuery.Where(w => w.SchoolClassId == schoolClassId.Value);
            }

            var taggedWorks = worksQuery.ToList();
            if (!taggedWorks.Any()) return 0;

            var workIds = taggedWorks.Select(w => w.Id).ToHashSet();
            var classIds = taggedWorks.Select(w => w.SchoolClassId).Distinct().ToHashSet();

            var studentsByClass = _db.Students
                .Where(s => classIds.Contains(s.SchoolClassId))
                .ToList()
                .GroupBy(s => s.SchoolClassId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var allTaskIds = taggedWorks.SelectMany(w => w.Tasks).Select(t => t.Id).ToHashSet();
            var scoresByStudentTask = _db.StudentTaskScores
                .Where(sc => allTaskIds.Contains(sc.WrittenWorkTaskId))
                .ToList()
                .GroupBy(sc => (sc.StudentId, sc.WrittenWorkTaskId))
                .ToDictionary(g => g.Key, g => g.First());

            var recordsByStudentWork = _db.StudentWorkRecords
                .Where(r => workIds.Contains(r.WrittenWorkId))
                .ToList()
                .GroupBy(r => (r.StudentId, r.WrittenWorkId))
                .ToDictionary(g => g.Key, g => g.First());

            var plannedAttendeesByWork = _db.PlannedRetakes
                .Include(pr => pr.Attendees)
                .Where(pr => workIds.Contains(pr.WrittenWorkId))
                .ToList()
                .GroupBy(pr => pr.WrittenWorkId)
                .ToDictionary(
                    g => g.Key,
                    g => g.SelectMany(pr => pr.Attendees).Select(a => a.StudentId).ToHashSet());

            var publishedMissions = _db.Missions
                .Where(m => m.IsPublished)
                .Select(m => new { m.Id, m.CompetencyId, m.DifficultyLevel })
                .ToList();

            var existingRecons = _db.RetakeRecons
                .Where(rr => workIds.Contains(rr.WrittenWorkId))
                .ToList()
                .ToDictionary(rr => (rr.StudentId, rr.WrittenWorkId));

            var now = DateTime.UtcNow;
            int changedCount = 0;

            foreach (var work in taggedWorks)
            {
                if (!studentsByClass.TryGetValue(work.SchoolClassId, out var classStudents)) continue;

                var targetStudents = work.IsIndividual && work.IndividualStudentId.HasValue
                    ? classStudents.Where(s => s.Id == work.IndividualStudentId.Value).ToList()
                    : classStudents;

                plannedAttendeesByWork.TryGetValue(work.Id, out var plannedSet);

                foreach (var student in targetStudents)
                {
                    recordsByStudentWork.TryGetValue((student.Id, work.Id), out var workRecord);
                    bool signedUpForRetake =
                        (workRecord != null && (workRecord.WantsToRetake || workRecord.IsRetakeActive))
                        || (plannedSet != null && plannedSet.Contains(student.Id));

                    string studentGroup = string.IsNullOrWhiteSpace(workRecord?.Group) ? "A" : workRecord!.Group!.Trim();
                    var relevantTasks = work.Tasks
                        .Where(t => t.TaskCompetencies.Any())
                        .Where(t => !work.HasGroups
                            || string.IsNullOrWhiteSpace(t.GroupName)
                            || string.Equals(t.GroupName.Trim(), studentGroup, StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    if (!relevantTasks.Any()) continue;

                    bool hasAnyScoreRecorded = relevantTasks.Any(t =>
                        scoresByStudentTask.TryGetValue((student.Id, t.Id), out var sc) &&
                        (sc.PointsLevel1.HasValue || sc.PointsLevel2.HasValue || sc.PointsLevel3.HasValue ||
                         sc.RetakePointsLevel1.HasValue || sc.RetakePointsLevel2.HasValue || sc.RetakePointsLevel3.HasValue));

                    // Jeśli uczeń nie pisał pracy (brak punktów) i nie zapisał się na poprawę -> pomijamy
                    if (!hasAnyScoreRecorded && !signedUpForRetake) continue;

                    var weakLevelsByComp = new Dictionary<int, (Competency Comp, HashSet<int> Levels)>();

                    foreach (var task in relevantTasks)
                    {
                        scoresByStudentTask.TryGetValue((student.Id, task.Id), out var score);

                        var lostOnTask = new HashSet<int>();
                        if (!hasAnyScoreRecorded && signedUpForRetake)
                        {
                            // Uczeń zapisał się na poprawę po nieobecności -> wszystkie poziomy występujące w zadaniu
                            if ((task.MaxPointsLevel1 ?? 0) > 0) lostOnTask.Add(1);
                            if ((task.MaxPointsLevel2 ?? 0) > 0) lostOnTask.Add(2);
                            if ((task.MaxPointsLevel3 ?? 0) > 0) lostOnTask.Add(3);
                        }
                        else if (score != null)
                        {
                            CheckLostLevel(1, task.MaxPointsLevel1, score.PointsLevel1, score.RetakePointsLevel1, lostOnTask);
                            CheckLostLevel(2, task.MaxPointsLevel2, score.PointsLevel2, score.RetakePointsLevel2, lostOnTask);
                            CheckLostLevel(3, task.MaxPointsLevel3, score.PointsLevel3, score.RetakePointsLevel3, lostOnTask);
                        }
                        else if (signedUpForRetake)
                        {
                            if ((task.MaxPointsLevel1 ?? 0) > 0) lostOnTask.Add(1);
                            if ((task.MaxPointsLevel2 ?? 0) > 0) lostOnTask.Add(2);
                            if ((task.MaxPointsLevel3 ?? 0) > 0) lostOnTask.Add(3);
                        }

                        if (!lostOnTask.Any()) continue;

                        foreach (var link in task.TaskCompetencies)
                        {
                            if (link.Competency == null) continue;

                            if (!weakLevelsByComp.TryGetValue(link.CompetencyId, out var entry))
                            {
                                entry = (link.Competency, new HashSet<int>());
                                weakLevelsByComp[link.CompetencyId] = entry;
                            }

                            if (link.DifficultyLevel.HasValue)
                            {
                                int linkLvl = (int)link.DifficultyLevel.Value;
                                if (lostOnTask.Contains(linkLvl))
                                {
                                    entry.Levels.Add(linkLvl);
                                }
                            }
                            else
                            {
                                foreach (var lvl in lostOnTask) entry.Levels.Add(lvl);
                            }
                        }
                    }

                    // Usuwamy wpisy bez żadnego utraconego poziomu
                    var weakEntries = weakLevelsByComp.Values
                        .Where(v => v.Levels.Count > 0)
                        .OrderBy(v => v.Comp.Code, StringComparer.OrdinalIgnoreCase)
                        .Select(v => new WeakCompetencyEntryDto
                        {
                            CompetencyId = v.Comp.SyncId,
                            CompetencyCode = v.Comp.Code,
                            CompetencyName = v.Comp.Name,
                            LostLevels = v.Levels.OrderBy(x => x).ToList()
                        })
                        .ToList();

                    var key = (student.Id, work.Id);
                    existingRecons.TryGetValue(key, out var existing);

                    if (!weakEntries.Any())
                    {
                        // Uczeń odrobił braki (np. na poprawie) -> archiwizujemy aktywny rekonesans
                        if (existing != null && existing.Status != RetakeReconStatus.Archived)
                        {
                            existing.Status = RetakeReconStatus.Archived;
                            existing.UpdatedAt = now;
                            changedCount++;
                        }
                        continue;
                    }

                    // Wyznaczamy liczbę wymaganych opublikowanych misji dokładnie jak w MatApp
                    var compIdBySync = weakLevelsByComp.Values.ToDictionary(v => v.Comp.SyncId, v => v.Comp.Id);
                    var matchingMissionIds = new HashSet<int>();
                    foreach (var weak in weakEntries)
                    {
                        if (!compIdBySync.TryGetValue(weak.CompetencyId, out int localCompId)) continue;
                        foreach (var m in publishedMissions)
                        {
                            if (m.CompetencyId != localCompId) continue;
                            if (weak.LostLevels.Count == 0 || weak.LostLevels.Contains((int)m.DifficultyLevel))
                            {
                                matchingMissionIds.Add(m.Id);
                            }
                        }
                    }

                    int requiredCount = matchingMissionIds.Count;
                    string weakJson = SerializePayload(weakEntries);

                    if (existing == null)
                    {
                        var created = new RetakeRecon
                        {
                            SyncId = Guid.NewGuid(),
                            StudentId = student.Id,
                            WrittenWorkId = work.Id,
                            WeakCompetenciesJson = weakJson,
                            Status = RetakeReconStatus.Active,
                            CompletedMissionsCount = 0,
                            RequiredMissionsCount = requiredCount,
                            CreatedAt = now,
                            UpdatedAt = now
                        };
                        _db.RetakeRecons.Add(created);
                        existingRecons[key] = created;
                        changedCount++;
                    }
                    else if (existing.Status != RetakeReconStatus.Archived)
                    {
                        bool needsUpdate =
                            !string.Equals(existing.WeakCompetenciesJson, weakJson, StringComparison.Ordinal) ||
                            existing.RequiredMissionsCount != requiredCount;

                        if (needsUpdate)
                        {
                            existing.WeakCompetenciesJson = weakJson;
                            existing.RequiredMissionsCount = requiredCount;
                            if (requiredCount > 0 && existing.CompletedMissionsCount >= requiredCount)
                            {
                                existing.Status = RetakeReconStatus.ReadyForRetake;
                            }
                            existing.UpdatedAt = now;
                            changedCount++;
                        }
                    }
                }
            }

            if (changedCount > 0)
            {
                _db.SaveChanges();
            }

            return changedCount;
        }

        private static void CheckLostLevel(int level, double? maxPts, double? origPts, double? retakePts, HashSet<int> lostSet)
        {
            if (!maxPts.HasValue || maxPts.Value <= 0) return;
            double bestEarned = Math.Max(origPts ?? 0.0, retakePts ?? 0.0);
            if (bestEarned < maxPts.Value - 0.001)
            {
                lostSet.Add(level);
            }
        }

        // =====================================================================
        // 9. ANALIZA ROZBIEŻNOŚCI (TRENING ATLAS vs REALNE PUNKTY ZE SPRAWDZIANU)
        // =====================================================================

        public sealed class DiscrepancyInsight
        {
            public int StudentId { get; set; }
            public int WrittenWorkId { get; set; }
            public string WorkTitle { get; set; } = string.Empty;
            public string WorkType { get; set; } = string.Empty;
            public int TrainingPercent { get; set; }
            public int ExamPercent { get; set; }
            public string NeutralLabel =>
                $"Rozbieżność: trening {TrainingPercent}% vs {WorkType.ToLowerInvariant()} {ExamPercent}% ({WorkTitle})";
        }

        /// <summary>
        /// Porównuje stan kompetencji z Atlasu (oraz skuteczność podejść w MatApp) z realnymi punktami
        /// w StudentTaskScores dla tych samych tagów kompetencji (WrittenWorkTaskCompetency).
        /// </summary>
        public List<DiscrepancyInsight> AnalyzeClassExamTrainingDiscrepancies(int schoolClassId)
        {
            _db.ChangeTracker.Clear();
            var insights = new List<DiscrepancyInsight>();

            var works = _db.WrittenWorks
                .Include(w => w.Tasks)
                    .ThenInclude(t => t.TaskCompetencies)
                .Where(w => w.SchoolClassId == schoolClassId && w.Tasks.Any(t => t.TaskCompetencies.Any()))
                .ToList();

            if (!works.Any()) return insights;

            var students = _db.Students.Where(s => s.SchoolClassId == schoolClassId).ToList();
            if (!students.Any()) return insights;

            var studentIds = students.Select(s => s.Id).ToHashSet();
            var workIds = works.Select(w => w.Id).ToHashSet();
            var taskIds = works.SelectMany(w => w.Tasks).Select(t => t.Id).ToHashSet();
            var compIds = works
                .SelectMany(w => w.Tasks)
                .SelectMany(t => t.TaskCompetencies)
                .Select(tc => tc.CompetencyId)
                .Distinct()
                .ToHashSet();

            var statesByKey = _db.StudentCompetencyStates
                .Where(s => studentIds.Contains(s.StudentId) && compIds.Contains(s.CompetencyId))
                .ToList()
                .ToDictionary(s => (s.StudentId, s.CompetencyId));

            var attemptsByStudentComp = _db.StudentTaskAttempts
                .Include(a => a.Mission)
                .Where(a => studentIds.Contains(a.StudentId) && compIds.Contains(a.Mission.CompetencyId))
                .ToList()
                .GroupBy(a => (a.StudentId, a.Mission.CompetencyId))
                .ToDictionary(g => g.Key, g => g.ToList());

            var scoresByKey = _db.StudentTaskScores
                .Where(sc => studentIds.Contains(sc.StudentId) && taskIds.Contains(sc.WrittenWorkTaskId))
                .ToList()
                .GroupBy(sc => (sc.StudentId, sc.WrittenWorkTaskId))
                .ToDictionary(g => g.Key, g => g.First());

            var recordsByKey = _db.StudentWorkRecords
                .Where(r => studentIds.Contains(r.StudentId) && workIds.Contains(r.WrittenWorkId))
                .ToList()
                .GroupBy(r => (r.StudentId, r.WrittenWorkId))
                .ToDictionary(g => g.Key, g => g.First());

            foreach (var work in works)
            {
                foreach (var student in students)
                {
                    recordsByKey.TryGetValue((student.Id, work.Id), out var rec);
                    if (rec?.IsAbsent == true) continue;

                    string studentGroup = string.IsNullOrWhiteSpace(rec?.Group) ? "A" : rec!.Group!.Trim();
                    var taggedTasks = work.Tasks
                        .Where(t => t.TaskCompetencies.Any())
                        .Where(t => !work.HasGroups
                            || string.IsNullOrWhiteSpace(t.GroupName)
                            || string.Equals(t.GroupName.Trim(), studentGroup, StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    if (!taggedTasks.Any()) continue;

                    double totalMax = 0;
                    double totalEarned = 0;
                    bool hasScore = false;
                    var matchedCompIds = new HashSet<int>();

                    foreach (var task in taggedTasks)
                    {
                        if (!scoresByKey.TryGetValue((student.Id, task.Id), out var sc)) continue;

                        double m1 = task.MaxPointsLevel1 ?? 0;
                        double m2 = task.MaxPointsLevel2 ?? 0;
                        double m3 = task.MaxPointsLevel3 ?? 0;
                        double taskMax = m1 + m2 + m3;
                        if (taskMax <= 0) continue;

                        if (sc.PointsLevel1.HasValue || sc.PointsLevel2.HasValue || sc.PointsLevel3.HasValue)
                        {
                            hasScore = true;
                            totalMax += taskMax;
                            totalEarned += (sc.PointsLevel1 ?? 0) + (sc.PointsLevel2 ?? 0) + (sc.PointsLevel3 ?? 0);
                            foreach (var tc in task.TaskCompetencies) matchedCompIds.Add(tc.CompetencyId);
                        }
                    }

                    if (!hasScore || totalMax <= 0 || !matchedCompIds.Any()) continue;

                    var trainingSamples = new List<double>();
                    foreach (var cid in matchedCompIds)
                    {
                        double? attemptRate = null;
                        if (attemptsByStudentComp.TryGetValue((student.Id, cid), out var attList) && attList.Count > 0)
                        {
                            attemptRate = attList.Count(a => a.IsCorrect) * 100.0 / attList.Count;
                        }

                        double? stageRate = null;
                        if (statesByKey.TryGetValue((student.Id, cid), out var st) && st.Stage >= CompetencyStage.Practiced)
                        {
                            stageRate = st.Stage switch
                            {
                                CompetencyStage.Expert => 100.0,
                                CompetencyStage.Consolidated => 92.0,
                                CompetencyStage.Mastered => 82.0,
                                _ => 60.0
                            };
                        }

                        if (attemptRate.HasValue && stageRate.HasValue)
                            trainingSamples.Add(Math.Max(attemptRate.Value, stageRate.Value));
                        else if (attemptRate.HasValue)
                            trainingSamples.Add(attemptRate.Value);
                        else if (stageRate.HasValue)
                            trainingSamples.Add(stageRate.Value);
                    }

                    if (!trainingSamples.Any()) continue;

                    int trainingPct = (int)Math.Round(trainingSamples.Average());
                    int examPct = (int)Math.Round(Math.Clamp(totalEarned / totalMax, 0.0, 1.0) * 100.0);

                    if (trainingPct >= 75 && examPct <= 45 && (trainingPct - examPct) >= 35)
                    {
                        insights.Add(new DiscrepancyInsight
                        {
                            StudentId = student.Id,
                            WrittenWorkId = work.Id,
                            WorkTitle = string.IsNullOrWhiteSpace(work.Title) ? "Praca pisemna" : work.Title,
                            WorkType = string.IsNullOrWhiteSpace(work.WorkType) ? "sprawdzian" : work.WorkType,
                            TrainingPercent = trainingPct,
                            ExamPercent = examPct
                        });
                    }
                }
            }

            return insights;
        }

        // =====================================================================
        // 10. HEATMAPA MARGINESU (100% ANONIMOWA AGREGACJA Z CHMURY LUB SQLITE)
        // =====================================================================

        public sealed class MarginHeatmapClusterDto
        {
            public Guid PdfMaterialSyncId { get; set; }
            public string ClassName { get; set; } = string.Empty;
            public int PageNumber { get; set; }
            public int ClusterX { get; set; }
            public int ClusterY { get; set; }
            public string? ParagraphAnchor { get; set; }
            public int PinCount { get; set; }
            public double CenterXPercent { get; set; }
            public double CenterYPercent { get; set; }
            public int FormulaCount { get; set; }
            public int TransitionCount { get; set; }
            public int DefinitionCount { get; set; }
            public DateTime? LastPinnedAt { get; set; }
        }

        private static string GetHeatmapCacheFilePath() =>
            System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "atlas_margin_heatmap_cache.json");

        public static void SaveMarginHeatmapCache(List<MarginHeatmapClusterDto> clusters)
        {
            try
            {
                string json = JsonSerializer.Serialize(clusters, PayloadJsonOptions);
                System.IO.File.WriteAllText(GetHeatmapCacheFilePath(), json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AtlasData] Ostrzeżenie zapisu cache heatmapy: {ex.Message}");
            }
        }

        public static List<MarginHeatmapClusterDto> LoadMarginHeatmapCache()
        {
            try
            {
                string path = GetHeatmapCacheFilePath();
                if (!System.IO.File.Exists(path)) return new List<MarginHeatmapClusterDto>();
                string json = System.IO.File.ReadAllText(path);
                return JsonSerializer.Deserialize<List<MarginHeatmapClusterDto>>(json, PayloadJsonOptions)
                    ?? new List<MarginHeatmapClusterDto>();
            }
            catch
            {
                return new List<MarginHeatmapClusterDto>();
            }
        }

        /// <summary>
        /// Zwraca 100% anonimowe klastry Heatmapy Marginesu dla wybranego PDF-a:
        /// priorytetowo ze zsynchronizowanego widoku atlas_margin_heatmap_view (cache),
        /// z awaryjnym wyliczeniem lokalnym z tabeli PdfMarginPins.
        /// </summary>
        public List<MarginHeatmapClusterDto> GetMarginHeatmapForPdf(PdfMaterial pdf, string? classNameFilter = null)
        {
            var cached = LoadMarginHeatmapCache()
                .Where(c => c.PdfMaterialSyncId == pdf.SyncId)
                .Where(c => string.IsNullOrWhiteSpace(classNameFilter) ||
                            string.Equals(c.ClassName.Trim(), classNameFilter.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (cached.Any())
            {
                return cached
                    .OrderByDescending(c => c.PinCount)
                    .ThenBy(c => c.PageNumber)
                    .ThenBy(c => c.CenterYPercent)
                    .ToList();
            }

            _db.ChangeTracker.Clear();
            IQueryable<PdfMarginPin> query = _db.PdfMarginPins
                .Include(p => p.SchoolClass)
                .Where(p => p.PdfMaterialId == pdf.Id);

            if (!string.IsNullOrWhiteSpace(classNameFilter))
            {
                string cls = classNameFilter.Trim().ToLowerInvariant();
                query = query.Where(p => p.SchoolClass != null && p.SchoolClass.Name.ToLower() == cls);
            }

            return query
                .ToList()
                .GroupBy(p => new
                {
                    ClassName = p.SchoolClass?.Name ?? "Klasa",
                    p.PageNumber,
                    ClusterX = Math.Clamp((int)Math.Floor(p.XPercent / 10.0), 0, 9),
                    ClusterY = Math.Clamp((int)Math.Floor(p.YPercent / 10.0), 0, 9),
                    p.ParagraphAnchor
                })
                .Select(g => new MarginHeatmapClusterDto
                {
                    PdfMaterialSyncId = pdf.SyncId,
                    ClassName = g.Key.ClassName,
                    PageNumber = g.Key.PageNumber,
                    ClusterX = g.Key.ClusterX,
                    ClusterY = g.Key.ClusterY,
                    ParagraphAnchor = g.Key.ParagraphAnchor,
                    PinCount = g.Count(),
                    CenterXPercent = Math.Round(g.Average(x => x.XPercent), 1),
                    CenterYPercent = Math.Round(g.Average(x => x.YPercent), 1),
                    FormulaCount = g.Count(x => x.NoteCategory == MarginPinCategory.Formula),
                    TransitionCount = g.Count(x => x.NoteCategory == MarginPinCategory.StepTransition),
                    DefinitionCount = g.Count(x => x.NoteCategory == MarginPinCategory.Definition),
                    LastPinnedAt = g.Max(x => x.CreatedAt)
                })
                .OrderByDescending(c => c.PinCount)
                .ThenBy(c => c.PageNumber)
                .ThenBy(c => c.CenterYPercent)
                .ToList();
        }

        // =====================================================================
        // 11. ETAP 3: EKSPEDYCJA KLASOWA (CO-OP) ORAZ SESJE ARENY BOSSA
        // =====================================================================

        public sealed class ClassExpeditionProgressPreviewDto
        {
            public Guid ExpeditionId { get; set; }
            public string ClassName { get; set; } = string.Empty;
            public Guid UnitRegionSyncId { get; set; }
            public int TargetPercent { get; set; } = 80;
            public double CurrentPercent { get; set; }
            public double RemainingFogPercent { get; set; }
            public bool CompletedExpedition { get; set; }
            public int ActiveParticipantsCount { get; set; }
            public bool FromCloudCache { get; set; }
            public DateTime? UpdatedAt { get; set; }
        }

        private static string GetExpeditionProgressCacheFilePath() =>
            System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "atlas_expedition_progress_cache.json");

        public static void SaveClassExpeditionProgressCache(List<ClassExpeditionProgressPreviewDto> rows)
        {
            try
            {
                string json = JsonSerializer.Serialize(rows, PayloadJsonOptions);
                System.IO.File.WriteAllText(GetExpeditionProgressCacheFilePath(), json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AtlasData] Ostrzeżenie zapisu cache ekspedycji: {ex.Message}");
            }
        }

        public static List<ClassExpeditionProgressPreviewDto> LoadClassExpeditionProgressCache()
        {
            try
            {
                string path = GetExpeditionProgressCacheFilePath();
                if (!System.IO.File.Exists(path)) return new List<ClassExpeditionProgressPreviewDto>();
                string json = System.IO.File.ReadAllText(path);
                return JsonSerializer.Deserialize<List<ClassExpeditionProgressPreviewDto>>(json, PayloadJsonOptions)
                    ?? new List<ClassExpeditionProgressPreviewDto>();
            }
            catch
            {
                return new List<ClassExpeditionProgressPreviewDto>();
            }
        }

        public ClassExpedition? GetClassExpedition(int schoolClassId, int unitRegionId)
        {
            _db.ChangeTracker.Clear();
            return _db.ClassExpeditions
                .Include(e => e.SchoolClass)
                .Include(e => e.UnitRegion)
                .FirstOrDefault(e => e.SchoolClassId == schoolClassId && e.UnitRegionId == unitRegionId);
        }

        public ClassExpedition SaveClassExpedition(
            int schoolClassId,
            int unitRegionId,
            string title,
            int targetPercent,
            bool isEnabled,
            string? rewardBadgeLabel,
            DateTime? deadlineAt = null)
        {
            int clampedTarget = Math.Clamp(targetPercent, 1, 100);
            string cleanTitle = string.IsNullOrWhiteSpace(title) ? "Ekspedycja klasowa" : title.Trim();
            string? cleanBadge = string.IsNullOrWhiteSpace(rewardBadgeLabel) ? null : rewardBadgeLabel.Trim();
            var now = DateTime.UtcNow;

            var existing = _db.ClassExpeditions
                .FirstOrDefault(e => e.SchoolClassId == schoolClassId && e.UnitRegionId == unitRegionId);

            if (existing == null)
            {
                existing = new ClassExpedition
                {
                    SyncId = Guid.NewGuid(),
                    SchoolClassId = schoolClassId,
                    UnitRegionId = unitRegionId,
                    Title = cleanTitle,
                    TargetPercent = clampedTarget,
                    DeadlineAt = deadlineAt?.ToUniversalTime(),
                    IsEnabled = isEnabled,
                    RewardBadgeLabel = cleanBadge,
                    UpdatedAt = now
                };
                _db.ClassExpeditions.Add(existing);
            }
            else
            {
                existing.Title = cleanTitle;
                existing.TargetPercent = clampedTarget;
                existing.DeadlineAt = deadlineAt?.ToUniversalTime();
                existing.IsEnabled = isEnabled;
                existing.RewardBadgeLabel = cleanBadge;
                existing.UpdatedAt = now;
            }

            _db.SaveChanges();
            return existing;
        }

        /// <summary>
        /// Zwraca zbiorczy podgląd postępu Wspólnej Mgły / Ekspedycji Klasowej dla wybranej klasy i działu:
        /// priorytetowo ze zsynchronizowanego widoku chmurowego, z lokalnym wyliczeniem zapasowym z SQLite.
        /// </summary>
        public ClassExpeditionProgressPreviewDto GetClassExpeditionProgressPreview(int schoolClassId, int unitRegionId)
        {
            _db.ChangeTracker.Clear();
            var schoolClass = _db.Classes.FirstOrDefault(c => c.Id == schoolClassId);
            var region = _db.UnitRegions.FirstOrDefault(r => r.Id == unitRegionId);
            var expedition = _db.ClassExpeditions
                .FirstOrDefault(e => e.SchoolClassId == schoolClassId && e.UnitRegionId == unitRegionId);
            int targetPct = expedition?.TargetPercent ?? 80;

            if (schoolClass != null && region != null)
            {
                var cached = LoadClassExpeditionProgressCache().FirstOrDefault(c =>
                    c.UnitRegionSyncId == region.SyncId &&
                    string.Equals(c.ClassName.Trim(), schoolClass.Name.Trim(), StringComparison.OrdinalIgnoreCase));

                if (cached != null)
                {
                    return new ClassExpeditionProgressPreviewDto
                    {
                        ExpeditionId = cached.ExpeditionId,
                        ClassName = cached.ClassName,
                        UnitRegionSyncId = cached.UnitRegionSyncId,
                        TargetPercent = targetPct,
                        CurrentPercent = cached.CurrentPercent,
                        RemainingFogPercent = cached.RemainingFogPercent,
                        CompletedExpedition = cached.CurrentPercent >= targetPct,
                        ActiveParticipantsCount = cached.ActiveParticipantsCount,
                        FromCloudCache = true,
                        UpdatedAt = cached.UpdatedAt
                    };
                }
            }

            // Lokalne wyliczenie zapasowe (identyczna formuła jak widok SQL atlas_class_expedition_progress_view)
            var mainCompIds = _db.Competencies
                .Include(c => c.TopicOutpost).ThenInclude(t => t.ChapterZone)
                .Where(c => c.TopicOutpost.ChapterZone.UnitRegionId == unitRegionId
                            && (c.DifficultyLevel == DifficultyLevel.Level1 || c.DifficultyLevel == DifficultyLevel.Level2))
                .Select(c => c.Id)
                .ToHashSet();

            var studentIds = _db.Students
                .Where(s => s.SchoolClassId == schoolClassId)
                .Select(s => s.Id)
                .ToHashSet();

            var states = _db.StudentCompetencyStates
                .Where(s => studentIds.Contains(s.StudentId) && mainCompIds.Contains(s.CompetencyId))
                .ToList();

            int activeParticipants = states
                .Where(s => s.Stage >= CompetencyStage.Exploring)
                .Select(s => s.StudentId)
                .Distinct()
                .Count();

            double weightSum = states.Sum(s => s.Stage switch
            {
                >= CompetencyStage.Mastered => 1.0,
                CompetencyStage.Practiced => 0.6,
                CompetencyStage.Exploring => 0.3,
                _ => 0.0
            });

            int denomStudents = Math.Max(activeParticipants, Math.Max(studentIds.Count, 1));
            double currentPct = mainCompIds.Count > 0
                ? Math.Clamp(Math.Round((weightSum / (mainCompIds.Count * denomStudents)) * 100.0, 1), 0.0, 100.0)
                : 0.0;

            return new ClassExpeditionProgressPreviewDto
            {
                ExpeditionId = expedition?.SyncId ?? Guid.Empty,
                ClassName = schoolClass?.Name ?? string.Empty,
                UnitRegionSyncId = region?.SyncId ?? Guid.Empty,
                TargetPercent = targetPct,
                CurrentPercent = currentPct,
                RemainingFogPercent = Math.Max(0.0, Math.Round(100.0 - currentPct, 1)),
                CompletedExpedition = currentPct >= targetPct,
                ActiveParticipantsCount = activeParticipants,
                FromCloudCache = false,
                UpdatedAt = DateTime.UtcNow
            };
        }

        public List<ArenaSession> GetClassArenaSessions(int schoolClassId, int maxRows = 100)
        {
            _db.ChangeTracker.Clear();
            return _db.ArenaSessions
                .Include(a => a.Student)
                .Include(a => a.UnitRegion)
                .Include(a => a.ChapterZone)
                .Where(a => a.Student.SchoolClassId == schoolClassId && a.TotalTasks > 0)
                .OrderByDescending(a => a.CompletedAt)
                .Take(Math.Max(1, maxRows))
                .ToList();
        }

        public List<ArenaSession> GetStudentArenaSessions(int studentId, int take = 12)
        {
            _db.ChangeTracker.Clear();
            return _db.ArenaSessions
                .Include(a => a.UnitRegion)
                .Include(a => a.ChapterZone)
                .Where(a => a.StudentId == studentId && a.TotalTasks > 0)
                .OrderByDescending(a => a.CompletedAt)
                .Take(Math.Max(1, take))
                .ToList();
        }
    }
}
