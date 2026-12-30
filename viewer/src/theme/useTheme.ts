import { createContext, useCallback, useContext, useLayoutEffect, useState, useSyncExternalStore } from 'react';
import { applyTheme, DARK_QUERY, readPreference, resolveTheme, THEME_KEY, type Theme, type ThemePreference } from './theme';

export const ThemeContext = createContext<Theme>('light');

export function useTheme(): Theme {
  return useContext(ThemeContext);
}

export function useThemePreference(): { preference: ThemePreference; theme: Theme; choose: (next: ThemePreference) => void } {
  const [preference, setPreference] = useState(storedPreference);
  const systemDark = useSyncExternalStore(subscribeToOs, osIsDark);
  const theme = resolveTheme(preference, systemDark);

  useLayoutEffect(() => applyTheme(document.documentElement, theme), [theme]);

  const choose = useCallback((next: ThemePreference) => {
    setPreference(next);
    try {
      localStorage.setItem(THEME_KEY, next);
    } catch {
      return;
    }
  }, []);
  return { preference, theme, choose };
}

function storedPreference(): ThemePreference {
  try {
    return readPreference(localStorage.getItem(THEME_KEY));
  } catch {
    return 'system';
  }
}

function subscribeToOs(onChange: () => void): () => void {
  const query = window.matchMedia(DARK_QUERY);
  query.addEventListener('change', onChange);
  return () => query.removeEventListener('change', onChange);
}

const osIsDark = () => window.matchMedia(DARK_QUERY).matches;
