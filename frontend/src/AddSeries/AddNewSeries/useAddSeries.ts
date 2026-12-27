import { useQueryClient } from '@tanstack/react-query';
import AddSeries from 'AddSeries/AddSeries';
import { AddSeriesOptions } from 'AddSeries/addSeriesOptionsStore';
import useApiMutation, {
  addOrUpdateQueryClientItem,
} from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import Language from 'Language/Language';
import Series from 'Series/Series';

interface AddSeriesPayload
  extends AddSeries,
    Omit<
      AddSeriesOptions,
      'monitor' | 'searchForMissingEpisodes' | 'searchForCutoffUnmetEpisodes'
    > {
  language: Language;
}

const DEFAULT_SERIES: AddSeries[] = [];

export const useLookupSeries = (
  query: string,
  language: Language,
  isEnabled = true
) => {
  const result = useApiQuery<AddSeries[]>({
    path: '/series/lookup',
    queryParams: {
      term: query,
      language: language.id,
    },
    queryOptions: {
      enabled: isEnabled && !!query,
      // Disable refetch on window focus to prevent refetching when the user switch tabs
      refetchOnWindowFocus: false,
    },
  });

  return {
    ...result,
    data: result.data ?? DEFAULT_SERIES,
  };
};

export const useAddSeries = () => {
  const queryClient = useQueryClient();

  const { isPending, error, mutate } = useApiMutation<Series, AddSeriesPayload>(
    {
      path: '/series',
      method: 'POST',
      mutationOptions: {
        onSuccess: async (newSeries) => {
          const { id, titleSlug, tvdbId } = newSeries;
          queryClient.setQueriesData<AddSeries[]>(
            { queryKey: ['/series/lookup'] },
            (results) =>
              results?.map((result) =>
                result.tvdbId === tvdbId
                  ? { ...result, existingSeries: { id, titleSlug } }
                  : result
              )
          );

          const seriesQuery = { queryKey: ['/series'], exact: true };
          const library = queryClient.getQueryState<Series[]>(
            seriesQuery.queryKey
          );

          if (library?.data) {
            queryClient.setQueryData(
              seriesQuery.queryKey,
              addOrUpdateQueryClientItem(library.data, newSeries, 'id')
            );

            if (library.fetchStatus !== 'idle') {
              queryClient.invalidateQueries(seriesQuery);
            }
          } else {
            // Restart the initial fetch; a single added show is not the library.
            await queryClient.cancelQueries(seriesQuery);
            queryClient.invalidateQueries(seriesQuery);
          }
        },
      },
    }
  );

  return {
    isAdding: isPending,
    addError: error,
    addSeries: mutate,
  };
};
