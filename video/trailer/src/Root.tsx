import { Composition } from "remotion";
import { Trailer, TOTAL } from "./Trailer";
import { DemonKingPromo, DK_TOTAL } from "./DemonKing";

export const Root = () => (
  <>
    <Composition id="Trailer" component={Trailer} durationInFrames={TOTAL} fps={30} width={1920} height={1080} />
    <Composition id="DemonKing" component={DemonKingPromo} durationInFrames={DK_TOTAL} fps={30} width={1080} height={1920} />
  </>
);
