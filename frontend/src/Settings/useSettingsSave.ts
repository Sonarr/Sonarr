import { useEffect } from 'react';
import useKeyboardShortcuts from 'Helpers/Hooks/useKeyboardShortcuts';
import useUnsavedChanges from 'Helpers/Hooks/useUnsavedChanges';

interface UseSettingsSaveOptions {
  hasPendingChanges?: boolean;
  onSavePress?: () => void;
  discardEditorChanges?: () => void;
}

export default function useSettingsSave({
  hasPendingChanges = false,
  onSavePress,
  discardEditorChanges,
}: UseSettingsSaveOptions) {
  const { bindShortcut, unbindShortcut } = useKeyboardShortcuts();
  const guard = useUnsavedChanges({
    hasUnsavedChanges: hasPendingChanges || !!discardEditorChanges,
    onDiscard: discardEditorChanges,
  });

  useEffect(() => {
    bindShortcut(
      'saveSettings',
      (e) => {
        e.preventDefault();

        if (hasPendingChanges) {
          onSavePress?.();
        }
      },
      { isGlobal: true }
    );

    return () => {
      unbindShortcut('saveSettings');
    };
  }, [hasPendingChanges, bindShortcut, unbindShortcut, onSavePress]);

  return guard;
}
