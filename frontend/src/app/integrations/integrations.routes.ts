import { Routes } from '@angular/router';
import { notBuilt } from '../shared/not-built';

export default [
  notBuilt('connectors', 'Connectors'),
  notBuilt('targets', 'Targets'),
  notBuilt('activity-log', 'Integration activity log'),
] satisfies Routes;
