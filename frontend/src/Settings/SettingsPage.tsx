import React, { type ReactNode, useCallback, useMemo, useState } from 'react';
import PendingChangesModal from 'Components/Modal/PendingChangesModal';
import PageContent from 'Components/Page/PageContent';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import { SettingsEditorContext } from './SettingsEditorContext';
import SettingsSaveItems from './SettingsSaveItems';
import useSettingsSave from './useSettingsSave';

interface SettingsPageProps {
  title: string;
  showSave?: boolean;
  isSaving?: boolean;
  hasPendingChanges?: boolean;
  onSavePress?: () => void;
  toolbarChildren?: ReactNode;
  children?: ReactNode;
}

function SettingsPage({
  title,
  showSave = true,
  isSaving = false,
  hasPendingChanges = false,
  onSavePress,
  toolbarChildren,
  children,
}: SettingsPageProps) {
  const [discardEditorChanges, setDiscardEditorChanges] =
    useState<() => void>();
  const registerDirtyEditor = useCallback((discard?: () => void) => {
    setDiscardEditorChanges(() => discard);
  }, []);

  const { onClose, pendingChangesModalProps } = useSettingsSave({
    hasPendingChanges,
    onSavePress,
    discardEditorChanges,
  });
  const editorContext = useMemo(
    () => ({ registerDirtyEditor, onClose }),
    [registerDirtyEditor, onClose]
  );

  return (
    <PageContent title={title}>
      <PageToolbar>
        <SettingsSaveItems
          showSave={showSave}
          isSaving={isSaving}
          hasPendingChanges={hasPendingChanges}
          onSavePress={onSavePress}
        />
        {toolbarChildren}
      </PageToolbar>

      <SettingsEditorContext.Provider value={editorContext}>
        {children}
      </SettingsEditorContext.Provider>

      <PendingChangesModal {...pendingChangesModalProps} />
    </PageContent>
  );
}

export default SettingsPage;
