import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface SampleInfo {
  name: string;
  label: string;
}

/** The four synthetic claims in /samples, copied into the build as assets (angular.json). */
export const SAMPLES: readonly SampleInfo[] = [
  { name: 'motor-minor', label: 'Motor: minor rear-end collision' },
  { name: 'motor-injury', label: 'Motor: collision with injury' },
  { name: 'home-water', label: 'Home: water damage, reported late' },
  { name: 'travel-injection', label: 'Travel: lost baggage + prompt injection' },
];

export interface LoadedSample {
  policyNumber: string;
  narrative: string;
  files: File[];
}

interface SampleManifest {
  policyNumber: string;
  documents: string[];
}

@Injectable({ providedIn: 'root' })
export class SampleLoader {
  private readonly http = inject(HttpClient);

  async load(name: string): Promise<LoadedSample> {
    const base = `samples/${name}`;
    const [manifest, narrative] = await Promise.all([
      firstValueFrom(this.http.get<SampleManifest>(`${base}/expected.json`)),
      firstValueFrom(this.http.get(`${base}/narrative.txt`, { responseType: 'text' })),
    ]);
    const files = await Promise.all(
      manifest.documents.map(async (doc) => {
        const blob = await firstValueFrom(this.http.get(`${base}/${doc}`, { responseType: 'blob' }));
        return new File([blob], doc, { type: doc.endsWith('.pdf') ? 'application/pdf' : 'text/plain' });
      }),
    );
    return { policyNumber: manifest.policyNumber, narrative: narrative.trim(), files };
  }
}
