using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.DecisionEngine;

namespace NzbDrone.Core.IndexerSearch
{
    // Only non-interactive anime season searches may omit permanently rejected
    // winners; their callers consume the grabbed count, not the rejected list.
    internal sealed class AnimeSeasonDecisionAccumulator
    {
        // A tuple key preserves GroupBy's treatment of a null GUID.
        private readonly Dictionary<ValueTuple<string>, int> _indices = new();
        private readonly List<(int RejectionCount, int IndexerPriority, DownloadDecision Decision)> _winners = new();

        public void AddRange(IEnumerable<DownloadDecision> decisions)
        {
            foreach (var decision in decisions)
            {
                var release = decision.RemoteEpisode.Release;
                var key = ValueTuple.Create(release.Guid);
                var count = decision.Rejections.Count();
                var priority = release.IndexerPriority;

                if (_indices.TryGetValue(key, out var index))
                {
                    var current = _winners[index];
                    if (count > current.RejectionCount ||
                        (count == current.RejectionCount && priority >= current.IndexerPriority))
                    {
                        continue;
                    }
                }
                else
                {
                    index = _winners.Count;
                    _indices.Add(key, index);
                    _winners.Add(default);
                }

                // Retain the comparison keys and first-seen position, not the
                // rejected release graph. Later appearances are still evaluated.
                _winners[index] = (count, priority, decision.Rejected ? null : decision);
            }
        }

        public List<DownloadDecision> GetDecisions()
        {
            return _winners.Where(w => w.Decision != null).Select(w => w.Decision).ToList();
        }
    }
}
