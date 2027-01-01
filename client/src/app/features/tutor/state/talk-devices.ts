import { Injectable } from '@angular/core';
import { PcmMicrophone } from '../../conversation/state/pcm-microphone';
import { VoicePlayer } from './voice-player';

/** The chunk length Deepgram's conversation model works best with. */
const CHUNK_MS = 80;

/** The phone's microphone and speaker, apart from the store so that tests can do without them. */
@Injectable({ providedIn: 'root' })
export class TalkDevices {
  readonly areSupported: boolean = PcmMicrophone.isSupported;

  /** Both must be opened straight from a tap. */
  microphone(): Pick<PcmMicrophone, 'start' | 'stop'> {
    return new PcmMicrophone(CHUNK_MS);
  }

  player(): Pick<VoicePlayer, 'playedMs' | 'isDone' | 'begin' | 'play' | 'end' | 'stop' | 'close'> {
    return new VoicePlayer();
  }
}
