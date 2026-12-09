import { Routes } from '@angular/router';
import { notBuilt } from '../shared/not-built';

export default [
  notBuilt('folders', 'Folders'),
  notBuilt('templates', 'Templates'),
  notBuilt('views', 'Views'),
] satisfies Routes;
