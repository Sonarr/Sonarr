import React, {
  createContext,
  ReactNode,
  useCallback,
  useContext,
  useId,
  useLayoutEffect,
  useMemo,
  useRef,
} from 'react';
import { type Blocker, useBlocker } from 'react-router';

interface NavigationGuard {
  dirtyForms: Set<string>;
  owner?: string;
  blocker: Blocker;
}

const NavigationGuardContext = createContext<NavigationGuard | null>(null);

function UnsavedChangesProvider({ children }: { children: ReactNode }) {
  const dirtyForms = useMemo(() => new Set<string>(), []);
  const owner = useRef<string>();

  // React Router supports one blocker. Let the most recently edited form
  // show its existing warning for the navigation.
  const shouldBlock = useCallback(() => {
    owner.current = Array.from(dirtyForms).pop();
    return owner.current !== undefined;
  }, [dirtyForms]);
  const blocker = useBlocker(shouldBlock);
  const guard = useMemo(
    () => ({ dirtyForms, owner: owner.current, blocker }),
    [blocker, dirtyForms]
  );

  return (
    <NavigationGuardContext.Provider value={guard}>
      {children}
    </NavigationGuardContext.Provider>
  );
}

export function useFormNavigationBlocker(hasUnsavedChanges: boolean) {
  const guard = useContext(NavigationGuardContext);
  const id = useId();
  const dirtyForms = guard?.dirtyForms;

  useLayoutEffect(() => {
    if (!dirtyForms || !hasUnsavedChanges) {
      return;
    }

    dirtyForms.add(id);

    return () => {
      dirtyForms.delete(id);
    };
  }, [dirtyForms, hasUnsavedChanges, id]);

  return guard?.owner === id ? guard.blocker : undefined;
}

export default UnsavedChangesProvider;
