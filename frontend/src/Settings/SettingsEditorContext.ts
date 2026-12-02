import { createContext, useContext, useLayoutEffect } from 'react';
import useModalCloseGuard from 'Helpers/Hooks/useModalCloseGuard';

interface SettingsEditorContextValue {
  registerDirtyEditor: (discard?: () => void) => void;
  onClose: () => void;
}

export const SettingsEditorContext =
  createContext<SettingsEditorContextValue | null>(null);

export function useSettingsEditorClose(
  hasPendingChanges: boolean,
  onModalClose: () => void
) {
  const context = useContext(SettingsEditorContext);

  if (!context) {
    throw new Error('Settings editor must be rendered inside a SettingsPage');
  }

  const { registerDirtyEditor, onClose } = context;

  // The settings page owns the router blocker for both forms.
  useLayoutEffect(() => {
    if (!hasPendingChanges) {
      return undefined;
    }

    registerDirtyEditor(onModalClose);

    return () => registerDirtyEditor();
  }, [hasPendingChanges, onModalClose, registerDirtyEditor]);

  const closeEditor = hasPendingChanges ? onClose : onModalClose;
  useModalCloseGuard(closeEditor);

  return closeEditor;
}
