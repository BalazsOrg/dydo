import fsd from '@feature-sliced/steiger-plugin';
import { defineConfig, type Plugin } from 'steiger';

export default defineConfig([
  fsd.plugin as Plugin,
  {
    rules: {
      'fsd/public-api': 'error',
      'fsd/no-public-api-sidestep': 'error',
      'fsd/segments-by-purpose': 'error',
      'fsd/shared-lib-grouping': 'error',
      'fsd/insignificant-slice': 'error',
      'fsd/no-ui-in-app': 'error',
      'fsd/typo-in-layer-name': 'error',
      'fsd/no-reserved-folder-names': 'error',
      'fsd/no-segmentless-slices': 'error',
      'fsd/no-segments-on-sliced-layers': 'error',
      'fsd/no-layer-public-api': 'error',
      'fsd/excessive-slicing': 'error',
      'fsd/inconsistent-naming': 'error',
      'fsd/repetitive-naming': 'error',
      'fsd/ambiguous-slice-names': 'error',
      'fsd/no-processes': 'error',
      'fsd/no-wildcard-exports': 'error',
      'fsd/import-locality': 'error',
    },
  },
]);
