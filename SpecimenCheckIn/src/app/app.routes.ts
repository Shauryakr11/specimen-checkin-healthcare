import { Routes } from '@angular/router';
import { CheckInComponent } from './components/check-in/check-in.component';

export const routes: Routes = [
  { path: '', redirectTo: '/check-in', pathMatch: 'full' },
  { path: 'check-in', component: CheckInComponent }
];
