import { createContext, useContext } from 'react';

export interface MapActions {
  /** Opens the ticket's own map. */
  openPlate: (id: string) => void;
  /** Shows its sub-tickets in place, or hides them again. */
  togglePlate: (id: string) => void;
}

export const MapActionsContext = createContext<MapActions>({ openPlate: () => undefined, togglePlate: () => undefined });

export function useMapActions(): MapActions {
  return useContext(MapActionsContext);
}
