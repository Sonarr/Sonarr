import { useQueryClient } from '@tanstack/react-query';
import moment from 'moment-timezone';
import { useCallback, useMemo } from 'react';
import { FilterBuilderTag } from 'Components/Filter/Builder/FilterBuilderRowValue';
import { Filter, FilterBuilderProp } from 'Filters/Filter';
import { useCustomFiltersList } from 'Filters/useCustomFilters';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import {
  filterBuilderTypes,
  filterBuilderValueTypes,
  sortDirections,
} from 'Helpers/Props';
import { FilterType } from 'Helpers/Props/filterTypes';
import getFilterTypePredicate from 'Helpers/Props/getFilterTypePredicate';
import { SortDirection } from 'Helpers/Props/sortDirections';
import sortByProp from 'Utilities/Array/sortByProp';
import dateFilterPredicate from 'Utilities/Date/dateFilterPredicate';
import clientSideFilterAndSort from 'Utilities/Filter/clientSideFilterAndSort';
import translate from 'Utilities/String/translate';
import Series, { Season, Statistics } from './Series';
import { useSeriesOptions } from './seriesOptionsStore';

export const FILTERS: Filter[] = [
  {
    key: 'all',
    label: () => translate('All'),
    filters: [],
  },
  {
    key: 'monitored',
    label: () => translate('MonitoredOnly'),
    filters: [
      {
        key: 'monitored',
        value: [true],
        type: 'equal',
      },
    ],
  },
  {
    key: 'unmonitored',
    label: () => translate('UnmonitoredOnly'),
    filters: [
      {
        key: 'monitored',
        value: [false],
        type: 'equal',
      },
    ],
  },
  {
    key: 'continuing',
    label: () => translate('ContinuingOnly'),
    filters: [
      {
        key: 'status',
        value: 'continuing',
        type: 'equal',
      },
    ],
  },
  {
    key: 'ended',
    label: () => translate('EndedOnly'),
    filters: [
      {
        key: 'status',
        value: 'ended',
        type: 'equal',
      },
    ],
  },
  {
    key: 'missing',
    label: () => translate('MissingEpisodes'),
    filters: [
      {
        key: 'missing',
        value: [true],
        type: 'equal',
      },
    ],
  },
];

const SORT_PREDICATES = {
  status: (item: Series, _: SortDirection) => {
    let result = 0;

    if (item.monitored) {
      result += 2;
    }

    if (item.status === 'continuing') {
      result++;
    }

    return result;
  },

  sizeOnDisk: (item: Series, _: SortDirection) => {
    return item.statistics?.sizeOnDisk ?? 0;
  },

  averageSizePerEpisode: (item: Series, _: SortDirection) => {
    const episodeFileCount = item.statistics?.episodeFileCount ?? 0;

    return episodeFileCount > 0
      ? (item.statistics?.sizeOnDisk ?? 0) / episodeFileCount
      : 0;
  },

  network: (item: Series, _: SortDirection) => {
    const { network } = item;

    return network?.toLowerCase() ?? '';
  },

  nextAiring: (item: Series, direction: SortDirection) => {
    const { nextAiring } = item;

    if (nextAiring) {
      return moment(nextAiring).unix();
    }

    return direction === sortDirections.DESCENDING ? 0 : Number.MAX_VALUE;
  },

  previousAiring: (item: Series, direction: SortDirection) => {
    const { previousAiring } = item;

    if (previousAiring) {
      return moment(previousAiring).unix();
    }

    return direction === sortDirections.DESCENDING
      ? Number.MAX_VALUE * -1
      : Number.MAX_VALUE;
  },

  episodeProgress: (item: Series, _: SortDirection) => {
    const statistics = item.statistics;

    const episodeCount = statistics?.episodeCount ?? 0;
    const episodeFileCount = statistics?.episodeFileCount ?? 0;

    const progress = episodeCount
      ? (episodeFileCount / episodeCount) * 100
      : 100;

    return progress + episodeCount / 1000000;
  },

  episodeCount: (item: Series, _: SortDirection) => {
    return item.statistics?.totalEpisodeCount ?? 0;
  },

  seasonCount: (item: Series, _: SortDirection) => {
    return item.statistics?.seasonCount ?? 0;
  },

  originalLanguage: (item: Series, _: SortDirection) => {
    const { originalLanguage } = item;

    return originalLanguage?.name ?? '';
  },

  language: (item: Series, _: SortDirection) => {
    const { language } = item;

    return language?.name ?? '';
  },

  seasonType: (item: Series, _: SortDirection) => {
    const { seasonType, seasonTypes } = item;

    return seasonTypes?.find((s) => s.type === seasonType)?.name ?? seasonType;
  },

  ratings: (item: Series, _: SortDirection) => {
    const { ratings } = item;

    return ratings.value ?? 0;
  },

  monitorNewItems: (item: Series, _: SortDirection) => {
    return item.monitorNewItems === 'all' ? 1 : 0;
  },
} as const;

const FILTER_PREDICATES = {
  episodeProgress: (item: Series, filterValue: number, type: FilterType) => {
    const { statistics } = item;
    const episodeCount = statistics?.episodeCount ?? 0;
    const episodeFileCount = statistics?.episodeFileCount ?? 0;

    const progress = episodeCount
      ? (episodeFileCount / episodeCount) * 100
      : 100;

    const predicate = getFilterTypePredicate(type);
    return predicate(progress, filterValue);
  },

  missing: (item: Series, _filterValue: boolean, _: FilterType) => {
    const { statistics } = item;
    const episodeCount = statistics?.episodeCount ?? 0;
    const episodeFileCount = statistics?.episodeFileCount ?? 0;
    return episodeCount - episodeFileCount > 0;
  },

  nextAiring: (
    item: Series,
    filterValue: string | { time: string; value: number },
    type: FilterType
  ) => {
    return dateFilterPredicate(item.nextAiring, filterValue, type);
  },

  previousAiring: (
    item: Series,
    filterValue: string | { time: string; value: number },
    type: FilterType
  ) => {
    return dateFilterPredicate(item.previousAiring, filterValue, type);
  },

  added: (
    item: Series,
    filterValue: string | { time: string; value: number },
    type: FilterType
  ) => {
    return dateFilterPredicate(item.added, filterValue, type);
  },

  ratings: (item: Series, filterValue: number, type: FilterType) => {
    const predicate = getFilterTypePredicate(type);
    const value = item.ratings.value ?? 0;
    return predicate(value * 10, filterValue);
  },

  ratingVotes: (item: Series, filterValue: number, type: FilterType) => {
    const predicate = getFilterTypePredicate(type);
    const votes = item.ratings.votes ?? 0;
    return predicate(votes, filterValue);
  },

  originalLanguage: (item: Series, filterValue: string, type: FilterType) => {
    const predicate = getFilterTypePredicate(type);
    const languageName = item.originalLanguage?.name ?? '';
    return predicate(languageName, filterValue);
  },

  releaseGroups: (item: Series, filterValue: string[], type: FilterType) => {
    const releaseGroups = item.statistics?.releaseGroups ?? [];
    const predicate = getFilterTypePredicate(type);
    return predicate(releaseGroups, filterValue);
  },

  videoDynamicRangeTypes: (
    item: Series,
    filterValue: string[],
    type: FilterType
  ) => {
    const videoDynamicRangeTypes =
      item.statistics?.videoDynamicRangeTypes ?? [];
    const predicate = getFilterTypePredicate(type);
    return predicate(videoDynamicRangeTypes, filterValue);
  },

  releaseTypes: (item: Series, filterValue: string[], type: FilterType) => {
    const releaseTypes = item.statistics?.releaseTypes ?? [];
    const predicate = getFilterTypePredicate(type);
    return predicate(releaseTypes, filterValue);
  },

  episodeFileQualities: (
    item: Series,
    filterValue: number[],
    type: FilterType
  ) => {
    const episodeFileQualities = (
      item.statistics?.episodeFileQualities ?? []
    ).map((q) => q.id);
    const predicate = getFilterTypePredicate(type);
    return predicate(episodeFileQualities, filterValue);
  },

  seasonCount: (item: Series, filterValue: number, type: FilterType) => {
    const predicate = getFilterTypePredicate(type);
    const seasonCount = item.statistics?.seasonCount ?? 0;
    return predicate(seasonCount, filterValue);
  },

  sizeOnDisk: (item: Series, filterValue: number, type: FilterType) => {
    const predicate = getFilterTypePredicate(type);
    const sizeOnDisk = item.statistics?.sizeOnDisk ?? 0;
    return predicate(sizeOnDisk, filterValue);
  },

  averageSizePerEpisode: (
    item: Series,
    filterValue: number,
    type: FilterType
  ) => {
    const predicate = getFilterTypePredicate(type);
    const episodeFileCount = item.statistics?.episodeFileCount ?? 0;
    const averageSize =
      episodeFileCount > 0
        ? (item.statistics?.sizeOnDisk ?? 0) / episodeFileCount
        : 0;
    return predicate(averageSize, filterValue);
  },

  hasMissingSeason: (item: Series, filterValue: boolean, type: FilterType) => {
    const predicate = getFilterTypePredicate(type);
    const { seasons = [] } = item;

    const hasMissingSeason = seasons.some((season) => {
      const { seasonNumber } = season;
      const statistics = season.statistics;
      const episodeFileCount = statistics?.episodeFileCount ?? 0;
      const episodeCount = statistics?.episodeCount ?? 0;
      const totalEpisodeCount = statistics?.totalEpisodeCount ?? 0;

      return (
        seasonNumber > 0 &&
        totalEpisodeCount > 0 &&
        episodeCount === totalEpisodeCount &&
        episodeFileCount === 0
      );
    });

    return predicate(hasMissingSeason, filterValue);
  },

  seasonsMonitoredStatus: (
    item: Series,
    filterValue: string,
    type: FilterType
  ) => {
    const predicate = getFilterTypePredicate(type);
    const { seasons = [] } = item;

    const { monitoredCount, unmonitoredCount } = seasons.reduce(
      (acc, { seasonNumber, monitored }) => {
        if (seasonNumber <= 0) {
          return acc;
        }

        if (monitored) {
          acc.monitoredCount++;
        } else {
          acc.unmonitoredCount++;
        }

        return acc;
      },
      { monitoredCount: 0, unmonitoredCount: 0 }
    );

    let seasonsMonitoredStatus = 'partial';

    if (monitoredCount === 0) {
      seasonsMonitoredStatus = 'none';
    } else if (unmonitoredCount === 0) {
      seasonsMonitoredStatus = 'all';
    }

    return predicate(seasonsMonitoredStatus, filterValue);
  },

  episodesMonitoredStatus: (
    item: Series,
    filterValue: string,
    type: FilterType
  ) => {
    const predicate = getFilterTypePredicate(type);
    const { seasons, statistics = {} as Statistics } = item;
    const { monitoredEpisodeCount = 0, totalEpisodeCount = 0 } = statistics;
    const specials = seasons?.find((s) => s.seasonNumber === 0);

    // The monitored count and total count include specials, but those areskipped
    // for seasons monitored status so we should to exclude them here too.

    const monitoredCount =
      monitoredEpisodeCount -
      (specials?.statistics?.monitoredEpisodeCount ?? 0);

    const totalCount =
      totalEpisodeCount - (specials?.statistics?.totalEpisodeCount ?? 0);

    let episodesMonitoredStatus = 'partial';

    if (monitoredCount === 0) {
      episodesMonitoredStatus = 'none';
    } else if (totalCount - monitoredCount === 0) {
      episodesMonitoredStatus = 'all';
    }

    return predicate(episodesMonitoredStatus, filterValue);
  },
} as const;

export const FILTER_BUILDER: FilterBuilderProp<Series>[] = [
  {
    name: 'monitored',
    label: () => translate('Monitored'),
    type: filterBuilderTypes.EXACT,
    valueType: filterBuilderValueTypes.BOOL,
  },
  {
    name: 'status',
    label: () => translate('Status'),
    type: filterBuilderTypes.EXACT,
    valueType: filterBuilderValueTypes.SERIES_STATUS,
  },
  {
    name: 'seriesType',
    label: () => translate('Type'),
    type: filterBuilderTypes.EXACT,
    valueType: filterBuilderValueTypes.SERIES_TYPES,
  },
  {
    name: 'title',
    label: () => translate('Title'),
    type: filterBuilderTypes.STRING,
  },
  {
    name: 'network',
    label: () => translate('Network'),
    type: filterBuilderTypes.ARRAY,
    optionsSelector: function (items: ReadonlyArray<Series>) {
      const tagList = items.reduce<FilterBuilderTag<string, string>[]>(
        (acc, series) => {
          if (series.network) {
            acc.push({
              id: series.network,
              name: series.network,
            });
          }

          return acc;
        },
        []
      );

      return tagList.sort(sortByProp('name'));
    },
  },
  {
    name: 'qualityProfileId',
    label: () => translate('QualityProfile'),
    type: filterBuilderTypes.EXACT,
    valueType: filterBuilderValueTypes.QUALITY_PROFILE,
  },
  {
    name: 'nextAiring',
    label: () => translate('NextAiring'),
    type: filterBuilderTypes.DATE,
    valueType: filterBuilderValueTypes.DATE,
  },
  {
    name: 'previousAiring',
    label: () => translate('PreviousAiring'),
    type: filterBuilderTypes.DATE,
    valueType: filterBuilderValueTypes.DATE,
  },
  {
    name: 'added',
    label: () => translate('Added'),
    type: filterBuilderTypes.DATE,
    valueType: filterBuilderValueTypes.DATE,
  },
  {
    name: 'seasonCount',
    label: () => translate('SeasonCount'),
    type: filterBuilderTypes.NUMBER,
  },
  {
    name: 'episodeProgress',
    label: () => translate('EpisodeProgress'),
    type: filterBuilderTypes.NUMBER,
  },
  {
    name: 'path',
    label: () => translate('Path'),
    type: filterBuilderTypes.STRING,
  },
  {
    name: 'rootFolderPath',
    label: () => translate('RootFolderPath'),
    type: filterBuilderTypes.EXACT,
  },
  {
    name: 'sizeOnDisk',
    label: () => translate('SizeOnDisk'),
    type: filterBuilderTypes.NUMBER,
    valueType: filterBuilderValueTypes.BYTES,
  },
  {
    name: 'averageSizePerEpisode',
    label: () => translate('AverageSizePerEpisode'),
    type: filterBuilderTypes.NUMBER,
    valueType: filterBuilderValueTypes.BYTES,
  },
  {
    name: 'genres',
    label: () => translate('Genres'),
    type: filterBuilderTypes.ARRAY,
    optionsSelector: function (items: ReadonlyArray<Series>) {
      const tagList = items.reduce<FilterBuilderTag<string, string>[]>(
        (acc, series) => {
          series.genres.forEach((genre) => {
            acc.push({
              id: genre,
              name: genre,
            });
          });

          return acc;
        },
        []
      );

      return tagList.sort(sortByProp('name'));
    },
  },
  {
    name: 'originalLanguage',
    label: () => translate('OriginalLanguage'),
    type: filterBuilderTypes.EXACT,
    optionsSelector: function (items: ReadonlyArray<Series>) {
      const languageList = items.reduce<FilterBuilderTag<string, string>[]>(
        (acc, series) => {
          if (series.originalLanguage) {
            acc.push({
              id: series.originalLanguage.name,
              name: series.originalLanguage.name,
            });
          }

          return acc;
        },
        []
      );

      return languageList.sort(sortByProp('name'));
    },
  },
  {
    name: 'releaseGroups',
    label: () => translate('ReleaseGroups'),
    type: filterBuilderTypes.ARRAY,
  },
  {
    name: 'videoDynamicRangeTypes',
    label: () => translate('VideoDynamicRangeTypes'),
    type: filterBuilderTypes.ARRAY,
  },
  {
    name: 'releaseTypes',
    label: () => translate('ReleaseTypes'),
    type: filterBuilderTypes.ARRAY,
    valueType: filterBuilderValueTypes.RELEASE_TYPES,
  },
  {
    name: 'episodeFileQualities',
    label: () => translate('EpisodeFileQualities'),
    type: filterBuilderTypes.ARRAY,
    valueType: filterBuilderValueTypes.QUALITY,
  },
  {
    name: 'ratings',
    label: () => translate('Rating'),
    type: filterBuilderTypes.NUMBER,
  },
  {
    name: 'ratingVotes',
    label: () => translate('RatingVotes'),
    type: filterBuilderTypes.NUMBER,
  },
  {
    name: 'certification',
    label: () => translate('Certification'),
    type: filterBuilderTypes.EXACT,
  },
  {
    name: 'tags',
    label: () => translate('Tags'),
    type: filterBuilderTypes.ARRAY,
    valueType: filterBuilderValueTypes.TAG,
  },
  {
    name: 'useSceneNumbering',
    label: () => translate('SceneNumbering'),
    type: filterBuilderTypes.EXACT,
  },
  {
    name: 'hasMissingSeason',
    label: () => translate('HasMissingSeason'),
    type: filterBuilderTypes.EXACT,
    valueType: filterBuilderValueTypes.BOOL,
  },
  {
    name: 'seasonsMonitoredStatus',
    label: () => translate('SeasonsMonitoredStatus'),
    type: filterBuilderTypes.EXACT,
    valueType: filterBuilderValueTypes.MONITORED_STATUS,
  },
  {
    name: 'episodesMonitoredStatus',
    label: () => translate('EpisodesMonitoredStatus'),
    type: filterBuilderTypes.EXACT,
    valueType: filterBuilderValueTypes.MONITORED_STATUS,
  },
  {
    name: 'year',
    label: () => translate('Year'),
    type: filterBuilderTypes.NUMBER,
  },
];

const DEFAULT_SERIES: Series[] = [];

const useSeries = () => {
  const { data, ...result } = useApiQuery<Series[]>({
    path: '/series',
    queryOptions: {
      staleTime: 5 * 60 * 1000,
      gcTime: Infinity,
    },
  });

  const seriesMap = useMemo(() => {
    if (!data) {
      return new Map<number, Series>();
    }

    return new Map<number, Series>(data.map((series) => [series.id, series]));
  }, [data]);

  return {
    ...result,
    data: data ?? DEFAULT_SERIES,
    seriesMap,
  };
};

export default useSeries;

export const useSeriesIndex = () => {
  const { selectedFilterKey, sortKey, sortDirection } = useSeriesOptions();
  const { data: seriesData = [], ...queryResult } = useSeries();
  const customFilters = useCustomFiltersList('series');

  const data = useMemo(() => {
    return clientSideFilterAndSort<
      Series,
      typeof FILTER_PREDICATES,
      typeof SORT_PREDICATES
    >(seriesData, {
      selectedFilterKey,
      filters: FILTERS,
      filterPredicates: FILTER_PREDICATES,
      customFilters,
      sortKey: sortKey as keyof Series,
      sortDirection,
      secondarySortKey: 'sortTitle',
      secondarySortDirection: 'ascending',
      sortPredicates: SORT_PREDICATES,
    });
  }, [customFilters, seriesData, selectedFilterKey, sortKey, sortDirection]);

  return {
    ...queryResult,
    data: data.data,
    totalItems: data.totalItems,
  };
};

export const useHasSeries = () => {
  const { data: seriesData = [] } = useSeries();

  return useMemo(() => {
    return seriesData.length > 0;
  }, [seriesData]);
};

export const useSingleSeries = (seriesId?: number) => {
  const { seriesMap } = useSeries();

  return useMemo(() => {
    if (!seriesId) {
      return undefined;
    }

    return seriesMap.get(seriesId);
  }, [seriesMap, seriesId]);
};

export const useMultipleSeries = (seriesIds: number[]) => {
  const { seriesMap } = useSeries();

  return useMemo(() => {
    if (seriesIds.length === 0) {
      return DEFAULT_SERIES;
    }

    return seriesIds.reduce((acc: Series[], seriesId) => {
      const series = seriesMap.get(seriesId);

      if (series) {
        acc.push(series);
      }

      return acc;
    }, []);
  }, [seriesMap, seriesIds]);
};

interface SaveSeriesPayload extends Partial<Series> {
  id: number;
}

interface SaveSeriesRequest extends Omit<SaveSeriesPayload, 'seasons'> {
  seasons?: Omit<Season, 'statistics'>[];
}

interface DeleteSeriesPayload {
  deleteFiles?: boolean;
  addImportListExclusion?: boolean;
}

interface ToggleSeriesMonitoredPayload {
  monitored: boolean;
}

interface ToggleSeasonMonitoredPayload {
  seasonNumber: number;
  monitored: boolean;
}

interface UpdateSeriesMonitorPayload {
  series: {
    id: number;
    monitored?: boolean;
    seasons?: {
      seasonNumber: number;
      monitored: boolean;
    }[];
  }[];
  monitoringOptions?: {
    monitor: string;
  };
}

interface BulkDeleteSeriesPayload {
  seriesIds: number[];
  deleteFiles?: boolean;
  addImportListExclusion?: boolean;
}

interface SaveSeriesEditorPayload {
  seriesIds: number[];
  monitored?: boolean;
  qualityProfileId?: number;
  seriesType?: string;
  seasonFolder?: boolean;
  rootFolderPath?: string;
  tags?: number[];
  applyTags?: string;
}

export const useSaveSeries = () => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    Series,
    SaveSeriesRequest,
    { data: SaveSeriesRequest; moveFiles: boolean }
  >({
    path: '/series',
    method: 'PUT',
    getRequest: ({ data, moveFiles }) => ({
      body: data,
      queryParams: { moveFiles },
    }),
    mutationOptions: {
      onSuccess: (updatedSeries) => {
        queryClient.setQueryData<Series[]>(['/series'], (oldSeries) => {
          if (!oldSeries) {
            return oldSeries;
          }

          return oldSeries.map((series) => {
            if (series.id === updatedSeries.id) {
              return {
                ...series,
                ...updatedSeries,
              };
            }

            return series;
          });
        });
      },
    },
  });

  const saveSeries = useCallback(
    (
      {
        alternateTitles,
        images,
        seasons,
        seasonTypes,
        statistics,
        translations,
        ...payload
      }: SaveSeriesPayload,
      moveFiles = false
    ) => {
      mutate({
        data: {
          ...payload,
          seasons: seasons?.map(({ statistics, ...season }) => season),
        },
        moveFiles,
      });
    },
    [mutate]
  );

  return {
    saveSeries,
    isSaving: isPending,
    saveError: error,
  };
};

export const useDeleteSeries = (
  seriesId: number,
  options: DeleteSeriesPayload
) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<unknown, void>({
    path: `/series/${seriesId}`,
    queryParams: {
      ...options,
    },
    method: 'DELETE',
    mutationOptions: {
      onSuccess: () => {
        queryClient.setQueryData<Series[]>(['/series'], (oldSeries) => {
          if (!oldSeries) {
            return oldSeries;
          }

          return oldSeries.filter((series) => series.id !== seriesId);
        });
      },
    },
  });

  return {
    deleteSeries: mutate,
    isDeleting: isPending,
    deleteError: error,
  };
};

export const useToggleSeriesMonitored = (seriesId: number) => {
  const queryClient = useQueryClient();
  const series = useSingleSeries(seriesId);

  const { mutate, isPending, error } = useApiMutation<
    Series,
    ToggleSeriesMonitoredPayload
  >({
    path: '/series',
    method: 'PUT',
    mutationOptions: {
      onSuccess: (updatedSeries) => {
        queryClient.setQueryData<Series[]>(['/series'], (oldSeries) => {
          if (!oldSeries) {
            return oldSeries;
          }

          return oldSeries.map((series) =>
            series.id === updatedSeries.id ? updatedSeries : series
          );
        });
      },
    },
  });
  const toggleSeriesMonitored = useCallback(
    (payload: ToggleSeriesMonitoredPayload) => {
      return mutate({ ...series, ...payload });
    },
    [series, mutate]
  );

  return {
    toggleSeriesMonitored,
    isTogglingSeriesMonitored: isPending,
    toggleSeriesMonitoredError: error,
  };
};

export const useToggleSeasonMonitored = (seriesId: number) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    Season,
    ToggleSeasonMonitoredPayload
  >({
    path: `/series/${seriesId}/season`,
    method: 'PUT',
    mutationOptions: {
      onSuccess: (updatedSeason) => {
        queryClient.setQueryData<Series[]>(['/series'], (oldSeries) => {
          if (!oldSeries) {
            return oldSeries;
          }

          return oldSeries.map((series) => {
            if (series.id === seriesId) {
              return {
                ...series,
                seasons: series.seasons.map((season) => {
                  if (season.seasonNumber === updatedSeason.seasonNumber) {
                    return {
                      ...season,
                      monitored: updatedSeason.monitored,
                    };
                  }

                  return season;
                }),
              };
            }

            return series;
          });
        });

        queryClient.invalidateQueries({
          queryKey: ['/episode', { seriesId }],
        });
      },
    },
  });

  return {
    toggleSeasonMonitored: mutate,
    isTogglingSeasonMonitored: isPending,
    toggleSeasonMonitoredError: error,
  };
};

export const useUpdateSeriesMonitor = (
  shouldFetchEpisodesAfterUpdate = false
) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    void,
    UpdateSeriesMonitorPayload
  >({
    path: '/seasonPass',
    method: 'POST',
    mutationOptions: {
      onSuccess: (_, variables) => {
        if (shouldFetchEpisodesAfterUpdate) {
          variables.series.forEach((s) => {
            queryClient.invalidateQueries({
              queryKey: ['/episode', { seriesId: s.id }],
            });
          });
        }

        queryClient.setQueryData<Series[]>(['/series'], (oldSeries) => {
          if (!oldSeries) {
            return oldSeries;
          }

          const updatedSeriesById = new Map(
            variables.series.map((s) => [s.id, s])
          );

          return oldSeries.map((series) => {
            const updatedSeries = updatedSeriesById.get(series.id);

            if (!updatedSeries) {
              return series;
            }

            return {
              ...series,
              monitored: updatedSeries.monitored ?? series.monitored,
              seasons: series.seasons.map((season) => {
                const updatedSeason = updatedSeries.seasons?.find(
                  (s) => s.seasonNumber === season.seasonNumber
                );

                if (updatedSeason) {
                  return {
                    ...season,
                    monitored: updatedSeason.monitored,
                  };
                }

                return season;
              }),
            };
          });
        });
      },
    },
  });

  return {
    updateSeriesMonitor: mutate,
    isUpdatingSeriesMonitor: isPending,
    updateSeriesMonitorError: error,
  };
};

export const useSaveSeriesEditor = () => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    Series[],
    SaveSeriesEditorPayload
  >({
    path: '/series/editor',
    method: 'PUT',
    mutationOptions: {
      onSuccess: (updatedSeries) => {
        queryClient.setQueryData<Series[]>(['/series'], (oldSeries) => {
          if (!oldSeries) {
            return oldSeries;
          }

          const updatedSeriesById = new Map(
            updatedSeries.map((updated) => [updated.id, updated])
          );

          return oldSeries.map((series) => {
            const updatedSeriesData = updatedSeriesById.get(series.id);

            if (updatedSeriesData) {
              const {
                alternateTitles,
                images,
                rootFolderPath,
                statistics,
                ...propsToUpdate
              } = updatedSeriesData;

              return { ...series, ...propsToUpdate };
            }

            return series;
          });
        });
      },
    },
  });

  return {
    saveSeriesEditor: mutate,
    isSavingSeriesEditor: isPending,
    saveSeriesEditorError: error,
  };
};

export const useBulkDeleteSeries = () => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    void,
    BulkDeleteSeriesPayload
  >({
    path: '/series/editor',
    method: 'DELETE',
    mutationOptions: {
      onSuccess: (_, variables) => {
        const seriesIds = new Set(variables.seriesIds);

        queryClient.setQueryData<Series[]>(['/series'], (oldSeries) => {
          if (!oldSeries) {
            return oldSeries;
          }

          return oldSeries.filter((series) => !seriesIds.has(series.id));
        });
      },
    },
  });

  return {
    bulkDeleteSeries: mutate,
    isBulkDeleting: isPending,
    bulkDeleteError: error,
  };
};
