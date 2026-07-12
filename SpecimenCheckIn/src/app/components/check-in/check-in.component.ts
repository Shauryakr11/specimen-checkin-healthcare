import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatBadgeModule } from '@angular/material/badge';
import { MatTableModule } from '@angular/material/table';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { FormsModule } from '@angular/forms';
import { ManifestService } from '../../services/manifest.service';
import { Manifest, Specimen, SpecimenStatus, ManifestStatus } from '../../models/manifest.model';

@Component({
  selector: 'app-check-in',
  standalone: true,
  imports: [
    CommonModule,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatBadgeModule,
    MatTableModule,
    MatChipsModule,
    MatProgressSpinnerModule,
    MatSnackBarModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    FormsModule
  ],
  templateUrl: './check-in.component.html',
  styleUrls: ['./check-in.component.scss']
})
export class CheckInComponent implements OnInit {
  manifests: Manifest[] = [];
  selectedManifest: Manifest | null = null;
  loading = false;
  SpecimenStatus = SpecimenStatus;
  ManifestStatus = ManifestStatus;
  displayedColumns: string[] = ['status', 'code', 'patient', 'site', 'provider', 'receivedBy', 'time', 'actions'];

  constructor(
    private manifestService: ManifestService,
    private snackBar: MatSnackBar,
    private dialog: MatDialog
  ) { }

  ngOnInit(): void {
    this.loadManifests();
    this.manifestService.selectedManifest$.subscribe(manifest => {
      if (manifest) {
        this.selectedManifest = manifest;
      }
    });
  }

  loadManifests(): void {
    this.loading = true;
    this.manifestService.getManifests().subscribe({
      next: (manifests) => {
        this.manifests = manifests;
        this.loading = false;
      },
      error: (error) => {
        console.error('Error loading manifests:', error);
        this.showError('Failed to load manifests');
        this.loading = false;
      }
    });
  }

  selectManifest(manifest: Manifest): void {
    this.loading = true;
    this.manifestService.getManifest(manifest.id).subscribe({
      next: (fullManifest) => {
        this.selectedManifest = fullManifest;
        this.loading = false;
      },
      error: (error) => {
        console.error('Error loading manifest:', error);
        this.showError('Failed to load manifest details');
        this.loading = false;
      }
    });
  }

  receiveSpecimen(specimen: Specimen): void {
    if (!this.selectedManifest) return;

    this.manifestService.receiveSpecimen(this.selectedManifest.id, specimen.id).subscribe({
      next: (response) => {
        this.showSuccess(response.message || 'Specimen received');
        this.loadManifests();
      },
      error: (error) => {
        this.showError(error.error?.error || 'Failed to receive specimen');
      }
    });
  }

  flagSpecimen(specimen: Specimen): void {
    if (!this.selectedManifest) return;

    const note = prompt('Enter reason for flagging this specimen:');
    if (!note) return;

    this.manifestService.flagSpecimen(this.selectedManifest.id, specimen.id, note).subscribe({
      next: (response) => {
        this.showSuccess(response.message || 'Specimen flagged');
        this.loadManifests();
      },
      error: (error) => {
        this.showError(error.error?.error || 'Failed to flag specimen');
      }
    });
  }

  closeManifest(): void {
    if (!this.selectedManifest) return;

    if (!confirm(`Close manifest ${this.selectedManifest.code}? This action cannot be undone.`)) {
      return;
    }

    this.manifestService.closeManifest(this.selectedManifest.id).subscribe({
      next: (response) => {
        this.showSuccess(response.message || 'Manifest closed');
        this.selectedManifest = null;
        this.loadManifests();
      },
      error: (error) => {
        this.showError(error.error?.error || 'Failed to close manifest');
      }
    });
  }

  getStatusClass(status: SpecimenStatus): string {
    switch (status) {
      case SpecimenStatus.Received:
        return 'status-received';
      case SpecimenStatus.Pending:
        return 'status-pending';
      case SpecimenStatus.Flagged:
        return 'status-flagged';
      case SpecimenStatus.Added:
        return 'status-added';
      default:
        return '';
    }
  }

  getManifestStatusClass(status: ManifestStatus): string {
    switch (status) {
      case ManifestStatus.Open:
        return 'status-open';
      case ManifestStatus.InTransit:
        return 'status-in-transit';
      case ManifestStatus.Closed:
        return 'status-closed';
      case ManifestStatus.ClosedWithDiscrepancy:
        return 'status-closed-discrepancy';
      default:
        return '';
    }
  }

  formatStatus(status: string): string {
    return status.replace(/([A-Z])/g, ' $1').trim();
  }

  canClose(): boolean {
    if (!this.selectedManifest) return false;
    return this.selectedManifest.pendingCount === 0 &&
           (this.selectedManifest.status === ManifestStatus.Open || 
            this.selectedManifest.status === ManifestStatus.InTransit);
  }

  private showSuccess(message: string): void {
    this.snackBar.open(message, 'Close', {
      duration: 3000,
      panelClass: ['success-snackbar']
    });
  }

  private showError(message: string): void {
    this.snackBar.open(message, 'Close', {
      duration: 5000,
      panelClass: ['error-snackbar']
    });
  }
}
