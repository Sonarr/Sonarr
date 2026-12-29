import React from 'react';
import { Navigate, Route } from 'react-router-dom';
import Blocklist from 'Activity/Blocklist/Blocklist';
import History from 'Activity/History/History';
import Queue from 'Activity/Queue/Queue';
import AddNewSeries from 'AddSeries/AddNewSeries/AddNewSeries';
import ImportSeries from 'AddSeries/ImportSeries/Import/ImportSeries';
import ImportSeriesSelectFolder from 'AddSeries/ImportSeries/SelectFolder/ImportSeriesSelectFolder';
import CalendarPage from 'Calendar/CalendarPage';
import NotFound from 'Components/NotFound';
import SeriesDetailsPage from 'Series/Details/SeriesDetailsPage';
import SeriesIndex from 'Series/Index/SeriesIndex';
import CustomFormatSettingsPage from 'Settings/CustomFormats/CustomFormatSettingsPage';
import DownloadClientSettings from 'Settings/DownloadClients/DownloadClientSettings';
import GeneralSettings from 'Settings/General/GeneralSettings';
import ImportListSettings from 'Settings/ImportLists/ImportListSettings';
import IndexerSettings from 'Settings/Indexers/IndexerSettings';
import MediaManagement from 'Settings/MediaManagement/MediaManagement';
import MetadataSettings from 'Settings/Metadata/MetadataSettings';
import MetadataSourceSettings from 'Settings/MetadataSource/MetadataSourceSettings';
import NotificationSettings from 'Settings/Notifications/NotificationSettings';
import Profiles from 'Settings/Profiles/Profiles';
import Quality from 'Settings/Quality/Quality';
import Settings from 'Settings/Settings';
import TagSettings from 'Settings/Tags/TagSettings';
import UISettings from 'Settings/UI/UISettings';
import Statistics from 'Statistics/Statistics';
import Backups from 'System/Backup/Backups';
import LogsTable from 'System/Events/LogsTable';
import AppLogFiles from 'System/Logs/App/AppLogFiles';
import UpdateLogFiles from 'System/Logs/Update/UpdateLogFiles';
import Status from 'System/Status/Status';
import Tasks from 'System/Tasks/Tasks';
import Updates from 'System/Updates/Updates';
import CutoffUnmet from 'Wanted/CutoffUnmet/CutoffUnmet';
import Missing from 'Wanted/Missing/Missing';

export const SERIES_INDEPENDENT = { seriesIndependent: true };

export function appRouteElements() {
  return (
    <>
      {/*
        Home (v5) — TODO: swap to <HomePage /> when the homepage redesign lands.
        Until then, "/" redirects to SeriesIndex and the sidebar's "Home" nav is hidden.
      */}

      <Route path="/" element={<Navigate to="/series" replace={true} />} />

      {/*
        Series
      */}

      <Route path="/series" element={<SeriesIndex />} />

      <Route path="/add/new" element={<AddNewSeries />} />

      <Route path="/add/import" element={<ImportSeriesSelectFolder />} />

      <Route path="/add/import/:rootFolderId" element={<ImportSeries />} />

      <Route
        path="/serieseditor"
        element={<Navigate to="/series" replace={true} />}
      />

      <Route
        path="/seasonpass"
        element={<Navigate to="/series" replace={true} />}
      />

      <Route
        path="/series/:titleSlug/:seriesId"
        element={<SeriesDetailsPage />}
      />

      <Route path="/series/:titleSlug" element={<SeriesDetailsPage />} />

      <Route path="/statistics" element={<Statistics />} />

      {/*
        Calendar
      */}

      <Route path="/calendar" element={<CalendarPage />} />

      {/*
        Activity
      */}

      <Route path="/activity/history" element={<History />} />

      <Route path="/activity/queue" element={<Queue />} />

      <Route path="/activity/blocklist" element={<Blocklist />} />

      {/*
        Wanted
      */}

      <Route path="/wanted/missing" element={<Missing />} />

      <Route path="/wanted/cutoffunmet" element={<CutoffUnmet />} />

      {/*
        Settings
      */}

      <Route
        path="/settings"
        element={<Settings />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/settings/mediamanagement"
        element={<MediaManagement />}
        handle={SERIES_INDEPENDENT}
      />

      <Route path="/settings/profiles" element={<Profiles />} />

      <Route
        path="/settings/quality"
        element={<Quality />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/settings/customformats"
        element={<CustomFormatSettingsPage />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/settings/indexers"
        element={<IndexerSettings />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/settings/downloadclients"
        element={<DownloadClientSettings />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/settings/importlists"
        element={<ImportListSettings />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/settings/connect"
        element={<NotificationSettings />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/settings/metadata"
        element={<MetadataSettings />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/settings/metadatasource"
        element={<MetadataSourceSettings />}
        handle={SERIES_INDEPENDENT}
      />

      <Route path="/settings/tags" element={<TagSettings />} />

      <Route
        path="/settings/general"
        element={<GeneralSettings />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/settings/ui"
        element={<UISettings />}
        handle={SERIES_INDEPENDENT}
      />

      {/*
        System
      */}

      <Route
        path="/system/status"
        element={<Status />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/system/tasks"
        element={<Tasks />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/system/backups"
        element={<Backups />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/system/updates"
        element={<Updates />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/system/events"
        element={<LogsTable />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/system/logs/files"
        element={<AppLogFiles />}
        handle={SERIES_INDEPENDENT}
      />

      <Route
        path="/system/logs/files/update"
        element={<UpdateLogFiles />}
        handle={SERIES_INDEPENDENT}
      />

      {/*
        Not Found
      */}

      <Route path="*" element={<NotFound />} handle={SERIES_INDEPENDENT} />
    </>
  );
}
