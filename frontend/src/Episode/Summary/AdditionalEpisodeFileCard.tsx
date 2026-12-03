import React, { useCallback } from 'react';
import { EpisodeEntity } from 'Episode/useEpisode';
import { useEpisodeFile } from 'EpisodeFile/EpisodeFileProvider';
import { useDeleteEpisodeFile } from 'EpisodeFile/useEpisodeFiles';
import EpisodeFileCard from './EpisodeFileCard';

interface AdditionalEpisodeFileCardProps {
  episodeFileId: number;
  episodeEntity: EpisodeEntity;
}

// A file kept for another wanted language of the same episode
function AdditionalEpisodeFileCard({
  episodeFileId,
  episodeEntity,
}: AdditionalEpisodeFileCardProps) {
  const episodeFile = useEpisodeFile(episodeFileId);

  const { deleteEpisodeFile } = useDeleteEpisodeFile(
    episodeFileId,
    episodeEntity
  );

  const handleDeleteEpisodeFile = useCallback(() => {
    deleteEpisodeFile();
  }, [deleteEpisodeFile]);

  if (!episodeFile?.path) {
    return null;
  }

  return (
    <EpisodeFileCard
      episodeFile={episodeFile}
      onDeleteEpisodeFile={handleDeleteEpisodeFile}
    />
  );
}

export default AdditionalEpisodeFileCard;
