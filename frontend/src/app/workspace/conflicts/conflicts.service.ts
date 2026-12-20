import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface ConflictMatchDto {
  source: 'Contact' | 'MatterParty' | string;
  entityId: string;
  displayName: string;
  contactType: string | null;
  email: string | null;
  matterId: string | null;
  matterCode: string | null;
  matterTitle: string | null;
  partyRole: string | null;
  isOpposingParty: boolean;
  similarityScore: number;
}

export interface ConflictSearchResponse {
  query: string;
  hasPotentialConflict: boolean;
  totalMatches: number;
  opposingPartyMatchCount: number;
  matches: ConflictMatchDto[];
}

@Injectable({ providedIn: 'root' })
export class ConflictsService {
  private readonly http = inject(HttpClient);

  search(query: string): Promise<ConflictSearchResponse> {
    const params = new HttpParams().set('q', query.trim());
    return firstValueFrom(
      this.http.get<ConflictSearchResponse>('/api/conflicts/search', {
        params,
        withCredentials: true,
      }),
    );
  }
}
