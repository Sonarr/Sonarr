import React, { useCallback, useState } from 'react';
import Link from 'Components/Link/Link';
import Popover from 'Components/Tooltip/Popover';
import Episode from 'Episode/Episode';
import EpisodeDetailsModal from 'Episode/EpisodeDetailsModal';
import EpisodeTitleLink from 'Episode/EpisodeTitleLink';
import Series from 'Series/Series';
import padNumber from 'Utilities/Number/padNumber';
import translate from 'Utilities/String/translate';
import styles from './EpisodeTitleCellContent.module.css';

interface EpisodeLinkProps {
  episode: Episode;
  onPress: (episode: Episode) => void;
}

function EpisodeLink({ episode, onPress }: EpisodeLinkProps) {
  const handlePress = useCallback(() => {
    onPress(episode);
  }, [episode, onPress]);

  return (
    <Link className={styles.link} onPress={handlePress}>
      {episode.title}
    </Link>
  );
}

interface EpisodeTitleCellContentProps {
  episodes: Episode[];
  isMultiSeason: boolean;
  series?: Series;
}

export default function EpisodeTitleCellContent({
  episodes,
  isMultiSeason,
  series,
}: EpisodeTitleCellContentProps) {
  const [selectedEpisode, setSelectedEpisode] = useState<Episode | null>(null);
  const [isDetailsModalOpen, setIsDetailsModalOpen] = useState(false);

  const handleEpisodePress = useCallback((episode: Episode) => {
    setSelectedEpisode(episode);
    setIsDetailsModalOpen(true);
  }, []);

  const handleModalClose = useCallback(() => {
    setIsDetailsModalOpen(false);
  }, []);

  if (episodes.length === 0 || !series) {
    return '-';
  }

  if (episodes.length === 1) {
    const episode = episodes[0];

    return (
      <EpisodeTitleLink
        episodeId={episode.id}
        seriesId={series.id}
        episodeTitle={episode.title}
        episodeEntity="episodes"
      />
    );
  }

  const modalEpisode = selectedEpisode ?? episodes[0];

  return (
    <>
      <Popover
        anchor={
          <span className={styles.multiple}>
            {translate('MultipleEpisodes')}
          </span>
        }
        title={translate('EpisodeTitles')}
        body={
          <>
            {episodes.map((episode) => {
              return (
                <div key={episode.id} className={styles.row}>
                  <div className={styles.episodeNumber}>
                    {isMultiSeason
                      ? `${episode.seasonNumber}x${padNumber(
                          episode.episodeNumber,
                          2
                        )}`
                      : episode.episodeNumber}
                  </div>

                  <EpisodeLink episode={episode} onPress={handleEpisodePress} />
                </div>
              );
            })}
          </>
        }
        position="right"
      />

      <EpisodeDetailsModal
        isOpen={isDetailsModalOpen}
        episodeId={modalEpisode.id}
        seriesId={series.id}
        episodeTitle={modalEpisode.title}
        episodeEntity="episodes"
        onModalClose={handleModalClose}
      />
    </>
  );
}
