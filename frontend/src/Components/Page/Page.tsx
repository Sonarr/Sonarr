import moment from 'moment-timezone';
import React, { useCallback, useEffect, useState } from 'react';
import { saveDimensions, useAppValue } from 'App/appStore';
import AppUpdatedModal from 'App/AppUpdatedModal';
import ConnectionLostModal from 'App/ConnectionLostModal';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import SignalRListener from 'Components/SignalRListener';
import AuthenticationRequiredModal from 'FirstRun/AuthenticationRequiredModal';
import useAppPage from 'Helpers/Hooks/useAppPage';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import { useSystemStatusData } from 'System/Status/useSystemStatus';
import translate from 'Utilities/String/translate';
import ErrorPage from './ErrorPage';
import PageHeader from './Header/PageHeader';
import LoadingPage from './LoadingPage';
import PageContent, { MAIN_CONTENT_ID } from './PageContent';
import PageContentBody from './PageContentBody';
import PageSidebar from './Sidebar/PageSidebar';
import styles from './Page.module.css';

interface PageProps {
  canRenderWithoutSeries: boolean;
  children: React.ReactNode;
}

function Page({ canRenderWithoutSeries, children }: PageProps) {
  const isUpdated = useAppValue('isUpdated');
  const isDisconnected = useAppValue('isDisconnected');
  const version = useAppValue('version');
  const {
    hasError,
    errors,
    isPopulated,
    isLocalStorageSupported,
    isSeriesReady,
  } = useAppPage();
  const [isUpdatedModalOpen, setIsUpdatedModalOpen] = useState(false);
  const [isConnectionLostModalOpen, setIsConnectionLostModalOpen] =
    useState(false);

  const { timeZone } = useUiSettingsValues();
  const { authentication } = useSystemStatusData();

  const authenticationEnabled = authentication !== 'none';

  const handleResize = useCallback(() => {
    saveDimensions({
      width: window.innerWidth,
      height: window.innerHeight,
    });
  }, []);

  useEffect(() => {
    window.addEventListener('resize', handleResize);

    return () => {
      window.removeEventListener('resize', handleResize);
    };
  }, [handleResize]);

  useEffect(() => {
    if (isDisconnected) {
      setIsConnectionLostModalOpen(true);
    }
  }, [isDisconnected]);

  useEffect(() => {
    if (isUpdated) {
      setIsUpdatedModalOpen(true);
    }
  }, [isUpdated]);

  useEffect(() => {
    try {
      moment.tz.setDefault(timeZone);
    } catch (error) {
      console.error(
        `Error converting to timezone ${timeZone}. Using system timezone.`,
        error
      );
    }
  }, [timeZone]);

  if (hasError || !isLocalStorageSupported) {
    return (
      <ErrorPage
        {...errors}
        version={version}
        isLocalStorageSupported={isLocalStorageSupported}
      />
    );
  }

  if (!isPopulated) {
    return <LoadingPage />;
  }

  return (
    <div className={styles.page}>
      {isSeriesReady ? <SignalRListener /> : null}

      <a className={styles.skipLink} href={`#${MAIN_CONTENT_ID}`}>
        {translate('SkipToMainContent')}
      </a>

      <PageHeader isSeriesReady={isSeriesReady} />

      <div className={styles.main}>
        <PageSidebar />

        {isSeriesReady || canRenderWithoutSeries ? (
          children
        ) : (
          <PageContent title="">
            <PageContentBody>
              {errors.seriesError ? (
                <ErrorPage
                  {...errors}
                  version={version}
                  isLocalStorageSupported={isLocalStorageSupported}
                />
              ) : (
                <LoadingIndicator />
              )}
            </PageContentBody>
          </PageContent>
        )}
      </div>

      <AppUpdatedModal isOpen={isUpdatedModalOpen} />

      <ConnectionLostModal isOpen={isConnectionLostModalOpen} />

      <AuthenticationRequiredModal isOpen={!authenticationEnabled} />
    </div>
  );
}

export default Page;
