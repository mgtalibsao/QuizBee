(() => {
  const root = document.getElementById("host-app");
  if (!root) return;
  const pin = root.dataset.pin;
  const byId = id => document.getElementById(id);
  const connection = new signalR.HubConnectionBuilder().withUrl("/hubs/game").withAutomaticReconnect().build();
  let timerHandle;
  let autoAdvanceHandle;
  let latest;

  const show = (id, visible) => byId(id).classList.toggle("d-none", !visible);
  const showError = error => {
    const node = byId("host-error");
    node.textContent = error?.message || String(error);
    node.classList.remove("d-none");
  };
  const invoke = (method, ...args) => connection.invoke(method, pin, ...args).catch(showError);
  const ordinal = rank => rank === 1 ? "st" : rank === 2 ? "nd" : rank === 3 ? "rd" : "th";
  const formatTime = milliseconds => `${(milliseconds / 1000).toFixed(2)} sec`;
  const optionLabels = ["A", "B", "C", "D"];

  function renderOptionContent(target, option, index) {
    const marker = document.createElement("span");
    marker.className = "answer-marker";
    marker.textContent = optionLabels[index];
    const copy = document.createElement("span");
    copy.className = "answer-copy";
    copy.textContent = option.isCorrect === null ? option.text : `${option.text} - ${option.answerCount} answer(s)`;
    target.append(marker, copy);
    if (option.isCorrect !== null) {
      const result = document.createElement("span");
      result.className = "answer-result";
      result.textContent = option.isCorrect ? "Correct" : "Incorrect";
      target.append(result);
    }
  }

  function renderQuestionWinner(result, animation = "None") {
    const target = byId("question-winner");
    target.replaceChildren();
    if (!result) return;

    const heading = document.createElement("h3");
    heading.textContent = "Fastest correct";
    target.append(heading);
    if (result.revealStatus === "Pending") {
      const message = document.createElement("p");
      message.textContent = result.correctAnswerCount
        ? `${Math.min(3, result.correctAnswerCount)} fastest correct result(s) ready. Choose an announcement.`
        : "No correct answer. You may reveal that result or skip the announcement.";
      target.append(message);
      return;
    }
    if (result.revealStatus === "Skipped") {
      const message = document.createElement("p");
      message.textContent = "Fastest-answer announcement skipped.";
      target.append(message);
      return;
    }
    if (result.revealStatus === "Hidden") {
      const message = document.createElement("p");
      message.textContent = "Fastest-answer announcements are hidden for this quiz.";
      target.append(message);
      return;
    }
    if (!result.placements.length) {
      const message = document.createElement("p");
      message.textContent = "No correct answer for this question.";
      target.append(message);
      return;
    }
    result.placements.forEach(entry => {
      const row = document.createElement("div");
      row.className = `winner-row winner-place-${entry.placement} winner-animation-${animation.toLowerCase()}`;
      [entry.placement + ordinal(entry.placement), entry.nickname, formatTime(entry.responseMilliseconds)].forEach(value => {
        const span = document.createElement("span");
        span.textContent = value;
        row.append(span);
      });
      target.append(row);
    });
  }

  function renderAnswerChart(entries) {
    const target = byId("answer-chart");
    target.replaceChildren();
    if (!entries?.length) return;
    const heading = document.createElement("h3");
    heading.textContent = "Answer distribution";
    target.append(heading);
    entries.forEach(entry => {
      const row = document.createElement("div");
      row.className = `chart-row option-${entry.label.toLowerCase()} ${entry.isCorrect ? "correct" : ""}`;
      row.innerHTML = `<div class="chart-label"></div><div class="chart-track"><div class="chart-fill"></div></div><strong></strong>`;
      row.children[0].textContent = `${entry.label}. ${entry.text}${entry.isCorrect ? " - Correct" : ""}`;
      row.children[1].firstElementChild.style.width = `${entry.percentage}%`;
      row.children[2].textContent = `${entry.answerCount} (${entry.percentage}%)`;
      target.append(row);
    });
  }

  function renderLeaderboard(entries, title) {
    const target = byId("leaderboard");
    target.replaceChildren();
    if (!entries?.length) return;
    const heading = document.createElement("h3");
    heading.textContent = title;
    target.append(heading);
    entries.forEach(entry => {
      const row = document.createElement("div");
      row.className = "leaderboard-row";
      [entry.rank, entry.nickname, entry.displayMetric].forEach(value => {
        const span = document.createElement("span");
        span.textContent = value;
        row.append(span);
      });
      target.append(row);
    });
  }

  function startTimer(snapshot) {
    clearInterval(timerHandle);
    const target = byId("timer");
    if (snapshot.state !== "QuestionOpen" || !snapshot.questionStartedAtUtc) {
      target.textContent = "";
      return;
    }
    const update = () => {
      const elapsed = (Date.now() - new Date(snapshot.questionStartedAtUtc).getTime()) / 1000;
      target.textContent = `${Math.max(0, Math.ceil(snapshot.question.timerSeconds - elapsed))} sec`;
    };
    update();
    timerHandle = setInterval(update, 250);
  }

  function startAutoAdvanceTimer(snapshot) {
    clearInterval(autoAdvanceHandle);
    const target = byId("auto-advance-status");
    if (!snapshot.automaticallyAdvanceAfterTimeout) {
      target.textContent = "Auto advance: disabled";
      return;
    }
    if (snapshot.isAutoAdvancePaused) {
      target.textContent = snapshot.questionWinner?.revealStatus === "Pending"
        ? "Auto advance: waiting for winner decision"
        : "Auto advance: paused by host";
      return;
    }
    if (!snapshot.autoAdvanceAtUtc) {
      target.textContent = snapshot.state === "QuestionOpen"
        ? "Auto advance: enabled after timeout"
        : "Auto advance: enabled";
      return;
    }
    const update = () => {
      const seconds = Math.max(0, Math.ceil((new Date(snapshot.autoAdvanceAtUtc).getTime() - Date.now()) / 1000));
      target.textContent = `Auto advance: next question in ${seconds} sec`;
    };
    update();
    autoAdvanceHandle = setInterval(update, 250);
  }

  function render(snapshot) {
    latest = snapshot;
    byId("host-error").classList.add("d-none");
    byId("connected-count").textContent = snapshot.connectedPlayerCount;
    byId("state-label").textContent = `${snapshot.state} · ${snapshot.projectorPhase}`;
    byId("question-progress").textContent = snapshot.currentQuestionNumber > 0
      ? `Question ${snapshot.currentQuestionNumber} of ${snapshot.totalQuestions}` : "";
    const closed = snapshot.state === "QuestionClosed" || snapshot.state === "Leaderboard";
    const pendingManualWinner = closed && snapshot.questionWinner?.revealStatus === "Pending"
      && snapshot.questionWinnerAnnouncementMode === "ManualReveal";
    show("lobby-panel", snapshot.state === "Lobby");
    show("start-game", snapshot.state === "Lobby");
    show("close-question", snapshot.state === "QuestionOpen");
    show("reveal-fastest", pendingManualWinner);
    show("reveal-top-three", pendingManualWinner);
    show("skip-winner", pendingManualWinner);
    show("show-leaderboard", closed && snapshot.canShowScoreboard && !snapshot.isScoreboardVisible);
    show("hide-scoreboard", closed && snapshot.isScoreboardVisible);
    show("next-question", closed);
    show("advance-presentation", closed && snapshot.questionWinner?.revealStatus !== "Pending"
      && snapshot.projectorPhase !== "Podium");
    show("pause-auto-advance", closed && snapshot.automaticallyAdvanceAfterTimeout
      && !snapshot.isAutoAdvancePaused && !!snapshot.autoAdvanceAtUtc);
    show("resume-auto-advance", closed && snapshot.automaticallyAdvanceAfterTimeout
      && snapshot.isAutoAdvancePaused && snapshot.questionWinner?.revealStatus !== "Pending");
    show("show-answer-chart", closed && snapshot.showAnswerDistributionChart && !snapshot.isAnswerChartVisible);
    show("hide-answer-chart", closed && snapshot.showAnswerDistributionChart && snapshot.isAnswerChartVisible);
    byId("toggle-lock").textContent = snapshot.isJoinLocked ? "Unlock joining" : "Lock joining";
    byId("answer-count").textContent = snapshot.state === "QuestionOpen" ? "0 answers received" : "";
    byId("winner-status").textContent = winnerStatus(snapshot);
    byId("scoreboard-status").textContent = scoreboardStatus(snapshot);
    byId("answer-chart-status").textContent = snapshot.showAnswerDistributionChart
      ? `Answer chart: ${snapshot.isAnswerChartVisible ? "visible" : "hidden"}`
      : "Answer chart: disabled";
    const options = byId("options");
    options.replaceChildren();
    const image = byId("question-image");
    image.classList.add("d-none");
    byId("leaderboard").replaceChildren();
    byId("answer-chart").replaceChildren();

    if (snapshot.question) {
      byId("question-text").textContent = snapshot.question.text;
      if (snapshot.question.imagePath) {
        image.src = snapshot.question.imagePath;
        image.classList.remove("d-none");
      }
      options.dataset.optionCount = snapshot.question.options.length;
      snapshot.question.options.forEach((option, index) => {
        const item = document.createElement("div");
        item.className = `answer-option option-${index + 1} ${option.isCorrect === true ? "correct" : option.isCorrect === false ? "wrong" : ""}`;
        renderOptionContent(item, option, index);
        options.append(item);
      });
    } else {
      byId("question-text").textContent = snapshot.state === "Completed" ? "Quiz complete" : "Waiting for players...";
    }
    renderQuestionWinner(snapshot.questionWinner, snapshot.winnerRevealAnimation);
    renderAnswerChart(snapshot.answerDistribution);
    if (snapshot.state === "Leaderboard") renderLeaderboard(snapshot.leaderboard, "Scoreboard");
    if (snapshot.state === "Completed") renderLeaderboard(snapshot.leaderboard, "Final podium");
    startTimer(snapshot);
    startAutoAdvanceTimer(snapshot);
  }

  function winnerStatus(snapshot) {
    const status = snapshot.questionWinner?.revealStatus;
    if (!status) return "Winner announcement: waiting";
    if (status === "Pending") return "Winner announcement: available but hidden";
    if (status === "RevealedFastestOnly") return "Winner announcement: fastest guest revealed";
    if (status === "RevealedTopThree") return "Winner announcement: top three revealed";
    if (status === "Skipped") return "Winner announcement: skipped";
    return "Winner announcement: hidden by quiz settings";
  }

  function scoreboardStatus(snapshot) {
    if (snapshot.leaderboardAnnouncementMode === "EndOfQuizOnly" && snapshot.state !== "Completed") return "Scoreboard: rankings locked until completion";
    return snapshot.isScoreboardVisible ? "Scoreboard: visible on display" : "Scoreboard: hidden on display";
  }

  connection.on("StateChanged", render);
  connection.on("PlayerCountChanged", (total, connected) => {
    if (connected !== null) byId("connected-count").textContent = connected;
  });
  connection.on("AnswerCountChanged", count => byId("answer-count").textContent = `${count} answer(s) received`);
  connection.onreconnected(() => invoke("WatchGame"));
  connection.onclose(showError);
  byId("start-game").addEventListener("click", () => invoke("StartGame"));
  byId("close-question").addEventListener("click", () => invoke("CloseQuestion"));
  byId("reveal-fastest").addEventListener("click", () => invoke("RevealFastestGuest"));
  byId("reveal-top-three").addEventListener("click", () => invoke("RevealTopThreeFastest"));
  byId("skip-winner").addEventListener("click", () => invoke("SkipQuestionWinnerReveal"));
  byId("show-leaderboard").addEventListener("click", () => invoke("ShowLeaderboard"));
  byId("hide-scoreboard").addEventListener("click", () => invoke("SetScoreboardVisibility", false));
  byId("next-question").addEventListener("click", () => invoke("NextQuestion"));
  byId("advance-presentation").addEventListener("click", () => invoke("AdvancePresentation"));
  byId("pause-auto-advance").addEventListener("click", () => invoke("SetAutoAdvancePaused", true));
  byId("resume-auto-advance").addEventListener("click", () => invoke("SetAutoAdvancePaused", false));
  byId("show-answer-chart").addEventListener("click", () => invoke("SetAnswerChartVisibility", true));
  byId("hide-answer-chart").addEventListener("click", () => invoke("SetAnswerChartVisibility", false));
  byId("toggle-lock").addEventListener("click", () => invoke("SetJoinLock", !latest?.isJoinLocked));
  connection.start().then(() => invoke("WatchGame")).catch(showError);
})();
