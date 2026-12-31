import { createContext, useContext } from 'react';

export interface MapActions {
  openPlate: (id: string) => void;
  togglePlate: (id: string) => void;
}

export const MapActionsContext = createContext<MapActions>({ openPlate: () => undefined, togglePlate: () => undefined });

export function useMapActions(): MapActions {
  return useContext(MapActionsContext);
}
