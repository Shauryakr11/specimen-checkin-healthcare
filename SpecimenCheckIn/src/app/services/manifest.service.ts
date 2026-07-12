import { Injectable } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable, BehaviorSubject } from 'rxjs';
import { tap } from 'rxjs/operators';
import { Manifest, Specimen, ApiResponse, ManifestStatus } from '../models/manifest.model';
import { environment } from '../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class ManifestService {
  private apiUrl = environment.apiUrl + '/api';
  private selectedManifestSubject = new BehaviorSubject<Manifest | null>(null);
  public selectedManifest$ = this.selectedManifestSubject.asObservable();

  // Simulating logged-in user - in production this would come from auth service
  private tenantId = 1; // PathLab Pro
  private userId = 'tech1';

  constructor(private http: HttpClient) { }

  private getHeaders(): HttpHeaders {
    return new HttpHeaders({
      'Content-Type': 'application/json',
      'X-Tenant-Id': this.tenantId.toString(),
      'X-User-Id': this.userId
    });
  }

  getManifests(status?: ManifestStatus): Observable<Manifest[]> {
    const url = status 
      ? `${this.apiUrl}/manifests?status=${status}`
      : `${this.apiUrl}/manifests`;
    return this.http.get<Manifest[]>(url, { headers: this.getHeaders() });
  }

  getManifest(id: number): Observable<Manifest> {
    return this.http.get<Manifest>(`${this.apiUrl}/manifests/${id}`, { headers: this.getHeaders() }).pipe(
      tap(manifest => this.selectedManifestSubject.next(manifest))
    );
  }

  receiveSpecimen(manifestId: number, specimenId: number): Observable<ApiResponse<Specimen>> {
    return this.http.post<ApiResponse<Specimen>>(
      `${this.apiUrl}/manifests/${manifestId}/specimens/${specimenId}/receive`,
      {},
      { headers: this.getHeaders() }
    ).pipe(
      tap(() => this.refreshManifest(manifestId))
    );
  }

  flagSpecimen(manifestId: number, specimenId: number, note: string): Observable<ApiResponse<any>> {
    return this.http.post<ApiResponse<any>>(
      `${this.apiUrl}/manifests/${manifestId}/specimens/${specimenId}/flag`,
      { note },
      { headers: this.getHeaders() }
    ).pipe(
      tap(() => this.refreshManifest(manifestId))
    );
  }

  addOffManifestSpecimen(manifestId: number, specimen: any): Observable<ApiResponse<Specimen>> {
    return this.http.post<ApiResponse<Specimen>>(
      `${this.apiUrl}/manifests/${manifestId}/specimens`,
      specimen,
      { headers: this.getHeaders() }
    ).pipe(
      tap(() => this.refreshManifest(manifestId))
    );
  }

  closeManifest(manifestId: number): Observable<ApiResponse<Manifest>> {
    return this.http.post<ApiResponse<Manifest>>(
      `${this.apiUrl}/manifests/${manifestId}/close`,
      {},
      { headers: this.getHeaders() }
    ).pipe(
      tap(() => this.refreshManifest(manifestId))
    );
  }

  selectManifest(manifest: Manifest | null): void {
    this.selectedManifestSubject.next(manifest);
  }

  private refreshManifest(manifestId: number): void {
    this.getManifest(manifestId).subscribe();
  }
}
