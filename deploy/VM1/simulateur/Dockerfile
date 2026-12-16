# Simulateur des parties en ligne : le build Linux du jeu, lancé sans écran avec -simulateur.
# jeu.zip = Hamlet-Havoc-StandaloneLinux64-vX.Y.Z.zip de la dernière release GitHub, téléchargé par deploy.yml
# (même version que le jeu des joueurs : le matchmaking refuse un client d'une autre version).
FROM busybox:1.37 AS unpack
COPY jeu.zip /jeu.zip
# Les droits d'exécution sont perdus par les artefacts GitHub : on les remet.
RUN mkdir /jeu && unzip -q /jeu.zip -d /jeu && chmod +x "/jeu/Hamlet Havoc.x86_64"

FROM debian:bookworm-slim
RUN useradd --uid 1654 --home-dir /tmp --no-create-home jeu
COPY --from=unpack /jeu /jeu
USER jeu
WORKDIR /jeu
# HOME=/tmp : Unity y écrit ses préférences (le système de fichiers du conteneur est en lecture seule).
ENV HOME=/tmp
EXPOSE 8082
ENTRYPOINT ["/jeu/Hamlet Havoc.x86_64", "-batchmode", "-nographics", "-simulateur", "-port", "8082", "-logFile", "-"]
